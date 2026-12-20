import { api, displayDate, el } from './fitgy-api.js?v=workout-results';

const $ = id => document.getElementById(id);
const workoutId = Number(new URLSearchParams(location.search).get('workoutId'));
const endpoint = '/api/workout-live/workout/' + workoutId;
let state;
let exerciseIndex = 0;
let selectedSet;
let techniqueByPlan = new Map();
let busy = false;

function notice(message, error = false) {
    const target = $('notice');
    target.textContent = message;
    target.dataset.error = String(error);
    target.hidden = !message;
}

const time = value => `${Math.floor(value / 60)}:${String(value % 60).padStart(2, '0')}`;
const sessionPath = suffix => '/api/workout-live/' + state.session.id + '/' + suffix;
const records = ex => state.results.find(result => result.exerciseId === ex.exerciseId)?.workoutSets ?? [];
const isActive = () => state.session?.status === 'InProgress';
const isFinished = () => state.session?.status === 'Completed' || state.workout.status === 'Completed' ||
    (!state.session && state.results.length > 0);
const doneCount = ex => records(ex).filter(set => set.isCompleted && set.setNumber <= ex.sets).length;
const remainingRest = session => session?.restStartedAtUtc
    ? Math.max(0, session.restDurationSeconds - Math.floor((Date.now() - Date.parse(session.restStartedAtUtc)) / 1000))
    : 0;

function renderTimers() {
    const session = state?.session;
    const now = Date.now();
    const start = Date.parse(session?.startedAtUtc);
    const end = Date.parse(session?.completedAtUtc || session?.pausedAtUtc) || now;
    const activeSeconds = session ? Math.max(0, Math.floor((end - start) / 1000) - session.totalPausedSeconds) : 0;
    $('timer').textContent = 'Время ' + time(activeSeconds);
    const active = session?.status === 'InProgress';
    const rest = remainingRest(session);
    const restTimer = $('rest-timer');
    restTimer.textContent = rest ? time(rest) : session?.restStartedAtUtc ? 'Отдых завершён' : 'Таймер готов';
    restTimer.dataset.running = String(rest > 0);
    $('rest-start').hidden = $('rest-duration-field').hidden = !active || Boolean(session.pausedAtUtc) || rest > 0;
    $('rest-stop').hidden = !active || Boolean(session.pausedAtUtc) || rest === 0;
    $('rest-shortcut').hidden = !active || rest === 0;
    $('rest-shortcut').textContent = 'Отдых ' + time(rest);
}

function numberField(label, value, attributes) {
    const field = el('label', label);
    const input = el('input');
    Object.assign(input, { type: 'number', value: value ?? '' }, attributes);
    field.append(input);
    return { field, input };
}

function renderSetArea(ex) {
    const target = $('set-area');
    target.replaceChildren();
    if (!isActive()) return;
    const logged = records(ex);
    const byNumber = new Map(logged.map(set => [set.setNumber, set]));
    const firstPending = Array.from({ length: ex.sets }, (_, index) => index + 1)
        .find(number => !byNumber.get(number)?.isCompleted);
    const number = selectedSet ?? firstPending ?? ex.sets;
    const tabs = el('div', undefined, 'set-tabs');
    tabs.setAttribute('role', 'group');
    tabs.setAttribute('aria-label', 'Подходы');
    for (let index = 1; index <= ex.sets; index++) {
        const set = byNumber.get(index);
        const button = el('button', set?.isCompleted ? `✓ ${index}` : String(index));
        button.type = 'button';
        button.dataset.done = String(Boolean(set?.isCompleted));
        button.setAttribute('aria-pressed', String(index === number));
        button.setAttribute('aria-label', `Подход ${index}${set?.isCompleted ? ', выполнен' : ''}`);
        button.addEventListener('click', () => {
            if (busy) return;
            selectedSet = index;
            renderSetArea(ex);
            $('set-repetitions').focus();
        });
        tabs.append(button);
    }
    const previous = byNumber.get(number);
    const lastSet = logged.filter(set => set.isCompleted && set.setNumber < number).at(-1);
    const repetitions = numberField('Повторы', previous?.repetitions ?? ex.repetitions,
        { id: 'set-repetitions', min: 0, max: 1000, required: true, inputMode: 'numeric' });
    const weight = numberField('Вес, кг', previous ? previous.weight : lastSet?.weight ?? ex.weight,
        { min: 0, max: 999999.99, step: '0.01', inputMode: 'decimal', placeholder: '—' });
    const done = el('input');
    done.type = 'checkbox';
    done.checked = previous?.isCompleted ?? true;
    const check = el('label', undefined, 'set-check');
    check.append(done, 'Подход выполнен');
    const form = el('form', undefined, 'live-set');
    const fields = el('div', undefined, 'set-fields');
    fields.append(repetitions.field, weight.field);
    const save = el('button', previous ? 'Сохранить изменения' : 'Записать подход', 'live-primary');
    save.type = 'submit';
    const paused = Boolean(state.session.pausedAtUtc);
    for (const control of [save, done, repetitions.input, weight.input]) control.disabled = paused;
    const subtitle = paused ? 'Продолжите тренировку, чтобы записать подход.' : `Подход ${number} из ${ex.sets}`;
    form.append(el('strong', subtitle, 'set-subtitle'), fields, check, save);
    form.addEventListener('submit', event => {
        event.preventDefault();
        run(save, async () => {
            await api(sessionPath(`exercises/${ex.exerciseId}/sets/${number}`), 'PUT', {
                repetitions: Number(repetitions.input.value),
                weight: weight.input.value === '' ? null : Number(weight.input.value),
                durationSeconds: previous?.durationSeconds ?? null,
                isCompleted: done.checked
            });
            selectedSet = done.checked ? undefined : number;
            await load();
            const moreWork = state.planned.some(item => doneCount(item) < item.sets);
            if (done.checked && !previous?.isCompleted && moreWork && ex.restSeconds > 0 && remainingRest(state.session) === 0) {
                try {
                    await api(sessionPath('rest/start'), 'POST', { durationSeconds: ex.restSeconds });
                    await load();
                } catch (error) {
                    notice(`Подход записан. Таймер: ${error.message}`, true);
                    return;
                }
            }
            notice(`Подход ${number} записан.`);
            const focus = !$('finish-jump').hidden ? $('finish-jump') :
                $('advance').hidden ? $('set-repetitions') : $('advance');
            focus?.focus({ preventScroll: true });
        });
    });
    target.append(tabs, form);
}

function choose(index, focus = false) {
    if (busy) return;
    exerciseIndex = index;
    selectedSet = undefined;
    render();
    if (focus) $('exercise-name').focus();
}

function setTargets(ex) {
    const range = ex.repetitionsMax > ex.repetitions ? `${ex.repetitions}–${ex.repetitionsMax}` : ex.repetitions;
    const values = [['Объём', `${ex.sets} × ${range}`], ['Отдых', `${ex.restSeconds} с`]];
    if (ex.weight != null) values.push(['Рабочий вес', `${ex.weight} кг`]);
    $('exercise-targets').replaceChildren(...values.map(([name, value]) => {
        const item = el('div');
        item.append(el('dt', name), el('dd', String(value)));
        return item;
    }));
}

function renderResults() {
    const region = $('workout-results');
    region.replaceChildren();
    const order = new Map(state.planned.map((ex, index) => [ex.exerciseId, index]));
    const results = [...state.results].sort((a, b) =>
        (order.get(a.exerciseId) ?? order.size) - (order.get(b.exerciseId) ?? order.size));
    for (const result of results) {
        const card = el('article', undefined, 'live-card');
        card.append(el('h2', result.exerciseName));
        if (result.workoutSets.length) {
            const sets = el('ul', undefined, 'logged-sets');
            for (const set of result.workoutSets) {
                const details = [`Подход ${set.setNumber}`, `${set.repetitions} повт.`];
                if (set.weight != null) details.push(`${set.weight} кг`);
                if (set.durationSeconds != null) details.push(`${set.durationSeconds} с`);
                if (!set.isCompleted) details.push('не завершён');
                sets.append(el('li', details.join(' · ')));
            }
            card.append(sets);
        } else {
            const details = [`Подходы: ${result.sets}`, `Повторы: ${result.repetitions}`];
            if (result.weight != null) details.push(`${result.weight} кг`);
            if (result.durationSeconds != null) details.push(`${result.durationSeconds} с`);
            card.append(el('p', details.join(' · ')));
        }
        region.append(card);
    }
    if (!results.length) region.append(el('p', 'Подходы в этой тренировке не записаны.', 'live-card'));
}

function render() {
    const { workout, session, planned } = state;
    const active = isActive();
    const paused = Boolean(session?.pausedAtUtc);
    const complete = isFinished();
    const date = displayDate(workout.date);
    $('workout-title').textContent = workout.title || (complete ? 'Результаты тренировки' : 'Тренировка');
    $('workout-summary').textContent = complete ? date : `${date} · ${workout.durationMinutes} мин по плану`;
    const status = $('session-state');
    status.hidden = false;
    status.dataset.state = complete ? 'completed' : paused ? 'paused' : 'default';
    status.textContent = complete ? 'Завершена' : paused ? 'На паузе' : active ? 'В процессе' : 'Готова к началу';
    $('workspace').hidden = complete;
    $('workout-results').hidden = !complete;
    if (complete) {
        $('progress-panel').hidden = true;
        renderResults();
        return;
    }

    const total = planned.reduce((sum, ex) => sum + ex.sets, 0);
    const done = planned.reduce((sum, ex) => sum + doneCount(ex), 0);
    $('progress-panel').hidden = !total;
    $('progress-label').textContent = `Подходы ${done} из ${total}`;
    $('progress').max = total || 1;
    $('progress').value = done;
    $('session-tools').hidden = !active;
    $('pause').hidden = !active || paused;
    $('resume').hidden = !active || !paused;
    $('finish-panel').hidden = !active || paused;
    $('finish-jump').hidden = !active || paused || done !== total;
    renderTimers();

    const ex = planned[exerciseIndex];
    $('empty-card').hidden = Boolean(ex);
    $('current-card').hidden = $('exercise-queue').hidden = !ex;
    if (!ex) {
        $('empty-content').textContent = 'В этой тренировке пока нет упражнений.';
        return;
    }
    $('exercise-position').textContent = `Упражнение ${exerciseIndex + 1} из ${planned.length}`;
    $('exercise-name').textContent = ex.exerciseName;
    $('exercise-notes').hidden = !ex.notes;
    $('exercise-notes').textContent = ex.notes ?? '';
    const technique = techniqueByPlan.get(ex.id);
    if ($('technique-text').textContent !== (technique ?? '')) $('technique').open = false;
    $('technique').hidden = !technique;
    $('technique-text').textContent = technique ?? '';
    setTargets(ex);
    renderSetArea(ex);
    $('start').hidden = Boolean(session);
    const next = planned.findIndex((item, index) => index > exerciseIndex && doneCount(item) < item.sets);
    const pending = next < 0 ? planned.findIndex(item => doneCount(item) < item.sets) : next;
    $('advance').hidden = !active || paused || doneCount(ex) < ex.sets || pending < 0;
    $('advance').onclick = () => choose(pending, true);
    $('exercises').replaceChildren(...planned.map((item, index) => {
        const row = el('li');
        const button = el('button');
        button.type = 'button';
        if (index === exerciseIndex) button.setAttribute('aria-current', 'step');
        button.append(el('span', String(index + 1)), el('span', item.exerciseName),
            el('small', `${doneCount(item)}/${item.sets}`));
        button.addEventListener('click', () => {
            choose(index, true);
            if (!remainingRest(session) && item.restSeconds > 0) $('rest-duration').value = item.restSeconds;
        });
        row.append(button);
        return row;
    }));
}

async function load(initial = false) {
    state = await api(endpoint, 'GET', undefined, AbortSignal.timeout(10000));
    if (initial && isActive()) {
        const pending = state.planned.findIndex(ex => doneCount(ex) < ex.sets);
        if (pending >= 0) exerciseIndex = pending;
    }
    if (initial && state.planned[exerciseIndex]?.restSeconds > 0)
        $('rest-duration').value = state.planned[exerciseIndex].restSeconds;
    render();
}

async function run(button, action) {
    if (busy) return;
    busy = true;
    if (button) button.disabled = true;
    notice('');
    try { await action(); }
    catch (error) { notice(error.message, true); }
    finally {
        busy = false;
        if (button) button.disabled = false;
    }
}

function post(button, path, payload) {
    return run(button, async () => {
        await api(path, 'POST', payload);
        await load();
        if (button?.id === 'start' || button?.id === 'resume') $('set-repetitions')?.focus({ preventScroll: true });
        if (button?.id === 'pause') $('resume').focus({ preventScroll: true });
    });
}

$('start').onclick = event => post(event.currentTarget, endpoint + '/start-or-restore');
$('pause').onclick = event => post(event.currentTarget, sessionPath('pause'));
$('resume').onclick = event => post(event.currentTarget, sessionPath('resume'));
$('rest-start').onclick = event => {
    const field = $('rest-duration');
    if (field.reportValidity()) post(event.currentTarget, sessionPath('rest/start'), { durationSeconds: Number(field.value) });
};
$('rest-stop').onclick = event => post(event.currentTarget, sessionPath('rest/stop'));
$('finish-jump').onclick = () => {
    const panel = $('finish-panel');
    panel.open = true;
    panel.querySelector('summary').focus();
};
$('finish-form').onsubmit = event => {
    event.preventDefault();
    const form = event.currentTarget;
    if (state.planned.some(ex => doneCount(ex) < ex.sets) && !confirm('Остались незаписанные подходы. Завершить тренировку?')) return;
    post(event.submitter, sessionPath('finish'), { rating: Number(form.elements.rating.value) || null,
        feedback: form.elements.feedback.value || null });
};

if (!Number.isSafeInteger(workoutId) || workoutId <= 0) {
    notice('Откройте тренировку из календаря.', true);
    $('workout-summary').textContent = '';
} else {
    load(true).then(async () => {
        if (isFinished()) return;
        try {
            const card = await api('/api/workout-editing/workouts/' + workoutId,
                'GET', undefined, AbortSignal.timeout(10000));
            techniqueByPlan = new Map(card.exercises.map(ex => [ex.planId, ex.executionTechnique]));
            const technique = techniqueByPlan.get(state.planned[exerciseIndex]?.id);
            $('technique').hidden = !technique;
            $('technique-text').textContent = technique ?? '';
        } catch {
            $('technique').hidden = true;
        }
    }, error => {
        $('workout-summary').textContent = '';
        notice(error.name === 'TimeoutError'
            ? 'Тренировка загружается слишком долго. Обновите страницу.'
            : error.message, true);
    });
}
setInterval(renderTimers, 1000);
