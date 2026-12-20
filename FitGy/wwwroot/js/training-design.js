import { notifyAction } from './action-notice.js';
import { api, el, localDate, workoutStates } from './fitgy-api.js';

const $ = id => document.getElementById(id);
const subtitle = document.querySelector('.exercise-subhead');
const today = localDate();
const dateLabel = (date, options) => new Date(date + 'T12:00:00').toLocaleDateString('ru-RU', options);
const shortDate = date => dateLabel(date, { day: 'numeric', month: 'short' });
const weekdays = ['Пн', 'Вт', 'Ср', 'Чт', 'Пт', 'Сб', 'Вс'];
const styles = { Completed: 'finished', Skipped: 'skipped', InProgress: 'active', Planned: 'planned' };
const marks = { finished: '✓', skipped: '×', active: '›', planned: '•', rest: '' };
let days = [], week = 0, selected, request = 0;
const statusLabel = day => day.workoutId ? workoutStates[day.workoutStatus] ?? day.workoutStatus : 'День отдыха';
const type = day => day.workoutId ? styles[day.workoutStatus] ?? 'planned' : 'rest';

function renderCalendar() {
    const target = $('new-calendar-weeks');
    target.replaceChildren();
    for (let start = 0; start < days.length; start += 7) {
        const chunk = days.slice(start, start + 7);
        const line = el('div', undefined, start / 7 === week ? 'week-row current-week' : 'week-row');
        const info = el('div', undefined, 'week-info');
        info.append(el('strong', 'Неделя ' + (start / 7 + 1)),
            el('small', shortDate(chunk[0].date) + ' — ' + shortDate(chunk.at(-1).date)));
        line.append(info);
        for (const day of chunk) {
            const state = type(day);
            const button = el('button', undefined, 'day-cell ' + state + (day.date === selected ? ' selected' : ''));
            button.type = 'button';
            button.dataset.date = day.date;
            button.dataset.state = day.workoutStatus ?? 'Rest';
            button.setAttribute('aria-label', shortDate(day.date) + ' · ' + statusLabel(day));
            button.setAttribute('aria-pressed', String(day.date === selected));
            if (day.date === today) button.setAttribute('aria-current', 'date');
            const mark = el('i', marks[state], 'state-icon ' + state);
            mark.setAttribute('aria-hidden', 'true');
            button.append(el('b', weekdays[day.dayOfWeek - 1]), el('span', dateLabel(day.date, { day: 'numeric' })), mark);
            button.onclick = () => choose(day.date, true);
            line.append(button);
        }
        target.append(line);
    }
    const chunk = days.slice(week * 7, week * 7 + 7);
    if (chunk.length) {
        $('mobile-week-label').textContent = 'Неделя ' + (week + 1);
        $('mobile-week-dates').textContent = shortDate(chunk[0].date) + ' — ' + shortDate(chunk.at(-1).date);
    }
    $('prev-week').disabled = week === 0;
    $('next-week').disabled = (week + 1) * 7 >= days.length;
}

async function choose(date, retainFocus = false) {
    const index = days.findIndex(day => day.date === date);
    if (index < 0) return;
    selected = date;
    $('calendar-date').value = date;
    week = Math.floor(index / 7);
    const day = days[index];
    const version = ++request;
    renderCalendar();
    if (retainFocus) document.querySelector('.day-cell.selected')?.focus();

    $('new-selected-title').textContent = (date === today ? 'Сегодня, ' : '') +
        dateLabel(date, { weekday: 'long', day: 'numeric', month: 'long' });
    const badge = $('new-selected-status');
    badge.className = 'detail-status ' + type(day);
    badge.textContent = statusLabel(day);
    badge.hidden = false;
    const start = $('new-start-workout');
    const edit = $('new-edit-workout');
    const complete = $('new-complete-workout');
    const status = $('training-action-status');
    status.textContent = '';
    $('new-exercises').replaceChildren();
    $('new-workout-summary').hidden = subtitle.hidden = !day.workoutId;
    $('day-rest-message').hidden = Boolean(day.workoutId);
    start.hidden = edit.hidden = complete.hidden = true;
    $('training-actions').hidden = !day.workoutId;
    complete.onclick = null;
    if (!day.workoutId) return;

    const id = day.workoutId;
    const workoutPath = '/html/workout.html?workoutId=' + id;
    const editPath = '/html/workout-edit.html?workoutId=' + id;
    const done = day.workoutStatus === 'Completed';
    const active = day.workoutStatus === 'InProgress';
    if (done) {
        start.href = workoutPath;
        start.lastElementChild.textContent = 'Открыть результаты';
        start.hidden = false;
    } else {
        start.href = workoutPath;
        start.lastElementChild.textContent = active ? 'Продолжить тренировку' : 'Начать тренировку';
        start.hidden = false;
        edit.href = editPath;
        edit.textContent = 'Редактировать';
        edit.hidden = active;
    }

    function showCompletionAction(undo) {
        complete.textContent = undo ? 'Отменить быструю отметку' : 'Отметить выполненной';
        complete.disabled = false;
        complete.hidden = false;
        complete.onclick = async () => {
            const message = undo ? 'Отменить быструю отметку о выполнении?' :
                'Отметить тренировку выполненной без записи подходов?';
            if (!confirm(message)) return;
            complete.disabled = true;
            const action = undo ? 'undo-quick-complete' : 'quick-complete';
            try {
                await api(`/api/workout-sessions/workout/${id}/${action}`, 'POST');
                notifyAction(undo ? 'Быстрая отметка отменена.' : 'Тренировка отмечена выполненной.');
                $('programs').dispatchEvent(new Event('change'));
            } catch (error) {
                if (version === request) {
                    status.textContent = error.message;
                    notifyAction(error.message, true);
                    complete.disabled = false;
                }
            }
        };
    }

    if (!done && !active) showCompletionAction(false);
    $('new-workout-name').textContent = 'Тренировка №' + day.sequenceNumber;
    $('new-duration').textContent = day.durationMinutes + ' мин';
    $('new-exercises-count').textContent = 'Загрузка…';
    try {
        const data = await api('/api/workout-editing/workouts/' + id);
        if (version !== request) return;
        $('new-workout-name').textContent = data.name || 'Тренировка №' + day.sequenceNumber;
        $('new-exercises-count').textContent = 'Упражнений: ' + data.exercises.length;
        if (done && data.completionMode === 'Quick') showCompletionAction(true);
        const list = $('new-exercises');
        if (!data.exercises.length) list.textContent = 'В тренировке пока нет упражнений.';
        for (const exercise of data.exercises) {
            const row = el('div', undefined, 'new-exercise-row');
            const reps = exercise.repetitionsMax > exercise.repetitions
                ? `${exercise.repetitions}–${exercise.repetitionsMax}` : exercise.repetitions;
            const title = el('span', exercise.name);
            if (exercise.notes) title.append(el('small', exercise.notes, 'exercise-guidance'));
            const prescription = el('span', `${exercise.sets} × ${reps}`, 'exercise-count');
            row.append(title, prescription);
            list.append(row);
        }
    } catch (error) {
        if (version === request) $('new-exercises').textContent = error.message;
    }
}

window.fitgyRenderTraining = (calendar, programName) => {
    request++;
    days = calendar?.days ?? [];
    $('new-program-name').textContent = programName || 'Моя программа тренировок';
    $('new-program-dates').textContent = days.length ?
        shortDate(calendar.startDate) + ' — ' + shortDate(calendar.endDate) :
        'Составьте программу под свою цель';
    $('no-program').hidden = Boolean(days.length);
    $('training-day').hidden = !days.length;
    $('mobile-week-switch').hidden = !days.length;
    $('calendar-state-legend').hidden = !days.length;
    const next = $('next-training');
    next.replaceChildren();
    const upcoming = days.find(day => day.date > today && day.workoutId && day.workoutStatus === 'Planned');
    next.hidden = !upcoming;
    if (upcoming) {
        const button = el('button', 'Следующая тренировка · ' + shortDate(upcoming.date));
        button.type = 'button';
        button.onclick = () => choose(upcoming.date);
        next.append(button);
    }
    if (days.length) {
        const initial = days.find(day => day.date === selected) ?? days.find(day => day.date === today) ??
            upcoming ?? days.find(day => day.workoutId) ?? days[0];
        choose(initial.date);
    } else {
        selected = null;
        week = 0;
        renderCalendar();
    }
};
window.fitgySelectTrainingDay = choose;

const tabs = [...document.querySelectorAll('.training-tabs [role="tab"]')];
function selectTab(tab, focus = false) {
    for (const button of tabs) {
        const selected = button === tab;
        button.setAttribute('aria-selected', String(selected));
        button.tabIndex = selected ? 0 : -1;
        $(button.getAttribute('aria-controls')).hidden = !selected;
    }
    if (focus) tab.focus();
}

tabs.forEach((tab, index) => {
    tab.addEventListener('click', () => selectTab(tab));
    tab.addEventListener('keydown', event => {
        let next;
        switch (event.key) {
            case 'ArrowLeft': next = (index + tabs.length - 1) % tabs.length; break;
            case 'ArrowRight': next = (index + 1) % tabs.length; break;
            case 'Home': next = 0; break;
            case 'End': next = tabs.length - 1; break;
            default: return;
        }
        event.preventDefault();
        selectTab(tabs[next], true);
    });
});
function openBuilder() {
    selectTab($('tab-builder'));
    $('settings-heading').focus();
}
function selectFromHash() {
    if (['#settings', '#training-management', '#training-content', '#program-builder'].includes(location.hash))
        selectTab($('tab-builder'));
    else if (location.hash === '#calendar')
        selectTab($('tab-calendar'));
}
selectFromHash();
window.addEventListener('hashchange', selectFromHash);
$('open-settings').onclick = openBuilder;
$('calendar-create-program').onclick = openBuilder;
$('prev-week').onclick = () => { if (week > 0) choose(days[(week - 1) * 7].date); };
$('next-week').onclick = () => { if ((week + 1) * 7 < days.length) choose(days[(week + 1) * 7].date); };

