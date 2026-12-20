import { notifyAction } from './action-notice.js';
import { api, el, link, option, localDate, displayDate } from './fitgy-api.js';

const $ = id => document.getElementById(id);
const today = localDate();
const form = $('settings-form');
const generateForm = $('generate-form');
const start = generateForm.elements.startDate;
const weeks = generateForm.elements.weeks;
const programs = $('programs');
const params = new URLSearchParams(location.search);
let confirmedPreview;
let previewVersion = 0;
let settingsVersion = 0;
let settingsReady = false;
let settingsLoadFailed = false;
let savingSettings = false;
let savedSettings = false;
let generating = false;
let savingProgram = false;
let calendarVersion = 0;
let changedSettings = false;
let statusVersion = 0;
let calendarDays = [];
const exerciseOptions = new Map();
let excludedExerciseIds = new Set();
const weekdays = [
    ['Пн', 'Понедельник'], ['Вт', 'Вторник'], ['Ср', 'Среда'], ['Чт', 'Четверг'],
    ['Пт', 'Пятница'], ['Сб', 'Суббота'], ['Вс', 'Воскресенье']
];
const plural = new Intl.PluralRules('ru');
const previewDate = new Intl.DateTimeFormat('ru-RU', { weekday: 'short', day: 'numeric', month: 'short' });

function countLabel(count, one, few, many) {
    const word = { one, few, many }[plural.select(count)];
    return `${count} ${word}`;
}

function setNotice(notice, message, state) {
    notice.hidden = !message;
    notice.dataset.state = state;
    notice.textContent = message || '';
}

async function run(action, button, statusId = 'notice') {
    const notice = $(statusId);
    const version = String(++statusVersion);
    notice.dataset.version = version;
    if (button) {
        button.disabled = true;
        button.setAttribute('aria-busy', 'true');
    }
    setNotice(notice, 'Загрузка…', 'loading');
    try {
        const result = await action();
        if (notice.dataset.version === version) {
            setNotice(notice, result, 'success');
            if (result) notifyAction(result);
        }
    } catch (error) {
        if (notice.dataset.version === version) {
            setNotice(notice, error.message, 'error');
            notifyAction(error.message, true);
            if (error.status === 401) notice.replaceChildren(link('Войти, чтобы открыть тренировки', '/html/login.html'));
        }
    } finally {
        if (button) {
            button.disabled = false;
            button.removeAttribute('aria-busy');
        }
    }
}

function checkbox(target, value, labelText, description) {
    const input = el('input');
    input.type = 'checkbox';
    input.value = value;
    if (description) input.setAttribute('aria-label', description);
    const label = el('label', undefined, 'training-option');
    label.append(input, document.createTextNode(labelText));
    target.append(label);
}

function invalidatePreview() {
    previewVersion++;
    confirmedPreview = undefined;
    $('preview').hidden = true;
    setNotice($('builder-status'), '', '');
}

function checkboxes(id) {
    return [...$(id).querySelectorAll('input')];
}

function selected(id) {
    return checkboxes(id).filter(input => input.checked).map(input => Number(input.value));
}

function renderExerciseExclusions() {
    const picker = $('excluded-exercise');
    const choices = [...exerciseOptions.values()]
        .filter(exercise => exercise.active && !excludedExerciseIds.has(exercise.id));
    picker.replaceChildren(option('', choices.length ? 'Выберите упражнение' : 'Нет упражнений для выбора'),
        ...choices.map(exercise => option(exercise.id, exercise.name)));
    picker.disabled = choices.length === 0 || excludedExerciseIds.size >= 30;

    const removeButton = (name, remove) => {
        const button = el('button', name + ' ×', 'outline-button');
        button.type = 'button';
        button.setAttribute('aria-label', 'Убрать: ' + name);
        button.addEventListener('click', () => {
            remove();
            renderExerciseExclusions();
            markSettingsChanged();
            $('excluded-exercise').focus();
        });
        return button;
    };
    const excluded = [...excludedExerciseIds].map(id =>
        removeButton(exerciseOptions.get(id)?.name ?? ('Удалённое упражнение № ' + id), () => excludedExerciseIds.delete(id)));
    $('excluded-exercises').replaceChildren(...excluded);
    if (!excluded.length) $('excluded-exercises').textContent = 'Упражнения не исключены.';
}

function populateSettings(settings) {
    for (const name of ['goal', 'fitnessLevel', 'sessionDurationMinutes'])
        form.elements[name].value = settings[name];
    form.elements.trainingLocation.value = settings.trainingLocation ?? 'home';
    excludedExerciseIds = new Set(settings.excludedExerciseIds ?? []);
    renderExerciseExclusions();
    for (const [id, values] of [['training-days', settings.trainingDays], ['equipment', settings.equipmentIds]])
        checkboxes(id).forEach(input => { input.checked = values.includes(Number(input.value)); });
}

function updateSettingsState() {
    const count = selected('training-days').length;
    $('weekday-count').textContent = count
        ? `${countLabel(count, 'тренировка', 'тренировки', 'тренировок')} в неделю`
        : 'Выберите хотя бы один день.';
    $('retry-settings').hidden = !settingsLoadFailed;
    $('builder-readiness').textContent = settingsLoadFailed ? 'Не удалось загрузить анкету тренировок.' :
        !settingsReady ? 'Загружаем анкету…' :
        changedSettings || !savedSettings ? 'Сначала сохраните анкету тренировок.' :
            'План будет составлен по сохранённой анкете.';
    $('jump-to-builder').hidden = !settingsReady || !savedSettings || changedSettings || savingSettings;
    $('save-settings').disabled = !settingsReady || savingSettings || (!changedSettings && savedSettings);
    $('preview-program').disabled = !settingsReady || !savedSettings || changedSettings || savingSettings || generating || savingProgram;
}

function renderPlannedDay(day) {
    const date = previewDate.format(new Date(day.date + 'T12:00:00'));
    if (day.type === 'Rest') return el('p', `${date} · День отдыха`, 'preview-rest-day');

    const detail = el('details', undefined, 'preview-day');
    const summary = el('summary');
    const heading = el('span', undefined, 'preview-day-heading');
    heading.append(el('strong', day.title || `Тренировка №${day.sequenceNumber}`),
        el('span', `${date} · ${day.durationMinutes} мин`));
    summary.append(heading);
    const content = el('div', undefined, 'preview-day-content');
    const list = el('ol', undefined, 'preview-exercises');
    for (const exercise of day.exercises) {
        const prescription = `${exercise.sets} × ${exercise.repetitions}, отдых ${exercise.restSeconds} с`;
        const item = el('li', undefined, 'preview-exercise');
        const items = el('div');
        items.append(el('strong', exercise.name), el('span', prescription));
        item.append(items);
        list.append(item);
    }
    content.append(list);
    detail.append(summary, content);
    return detail;
}

function renderPreview(preview) {
    const summary = [
        `${displayDate(preview.startDate)} — ${displayDate(preview.endDate)}`,
        countLabel(preview.trainingDaysCount, 'тренировка', 'тренировки', 'тренировок'),
        countLabel(preview.restDaysCount, 'день отдыха', 'дня отдыха', 'дней отдыха')
    ];
    $('preview-summary').textContent = summary.filter(Boolean).join(' · ');
    const warnings = preview.warnings ?? [];
    $('preview-warnings').hidden = !warnings.length;
    $('preview-warning-list').replaceChildren(...warnings.map(warning => el('li', warning)));
    const target = $('preview-days');
    target.replaceChildren();
    for (let i = 0; i < preview.days.length; i += 7) {
        const days = preview.days.slice(i, i + 7);
        const week = el('details', undefined, 'preview-week');
        const summary = el('summary');
        const heading = el('span', undefined, 'preview-week-heading');
        heading.append(el('strong', `Неделя ${i / 7 + 1}`),
            el('span', `${displayDate(days[0].date)} — ${displayDate(days.at(-1).date)}`));
        const schedule = el('div', undefined, 'preview-schedule');
        summary.append(heading);
        schedule.append(...days.map(renderPlannedDay));
        week.open = i === 0;
        week.append(summary, schedule);
        if (week.open) schedule.querySelector('details')?.setAttribute('open', '');
        target.append(week);
    }
    $('preview').hidden = false;
    $('preview-heading').focus();
}

async function loadCalendar() {
    const version = ++calendarVersion;
    calendarDays = [];
    $('calendar-date-field').hidden = true;
    $('calendar-filters').hidden = !programs.value;
    $('calendar-summary').hidden = !programs.value;
    if (!programs.value) {
        window.fitgyRenderTraining?.(null);
        $('calendar-summary').textContent = 'Сохранённых программ пока нет.';
        return;
    }
    $('calendar-summary').textContent = 'Загрузка календаря…';
    const calendar = await api(`/api/workout-calendar/program/${programs.value}?asOf=${today}`);
    if (version !== calendarVersion) return;
    calendarDays = calendar.days;
    $('calendar-summary').textContent =
        `${displayDate(calendar.startDate)} — ${displayDate(calendar.endDate)} · ${countLabel(calendar.trainingDaysCount, 'тренировка', 'тренировки', 'тренировок')}`;
    const date = $('calendar-date');
    date.min = calendar.startDate;
    date.max = calendar.endDate;
    date.value = today >= date.min && today <= date.max ? today : date.min;
    $('calendar-date-field').hidden = false;
    window.fitgyRenderTraining?.(calendar, [...programs.options].find(o => o.selected)?.textContent);
}

async function loadPrograms(selectedId) {
    const list = await api('/api/workout-programs');
    programs.replaceChildren();
    const available = list.filter(program => {
        const days = (Date.parse(program.endDate) - Date.parse(program.startDate)) / 86400000 + 1;
        return days >= 7 && days <= 56;
    }).sort((a, b) => Number(a.isArchived) - Number(b.isArchived) || b.startDate.localeCompare(a.startDate) || b.id - a.id);
    for (const program of available) {
        programs.append(option(program.id, program.isArchived ? program.name + ' · архив' : program.name));
    }
    const selected = available.find(program => program.id === Number(selectedId)) ??
        available.find(program => !program.isArchived && program.startDate <= today && today <= program.endDate);
    if (selected) programs.value = selected.id;
    await loadCalendar();
}

function markSettingsChanged() {
    settingsVersion++;
    changedSettings = true;
    setNotice($('settings-status'), '', '');
    invalidatePreview();
    updateSettingsState();
}
form.addEventListener('input', event => {
    if (event.target.id !== 'excluded-exercise') markSettingsChanged();
});
$('excluded-exercise').addEventListener('change', event => {
    const id = Number(event.target.value);
    if (!exerciseOptions.get(id)?.active || excludedExerciseIds.size >= 30) return;
    excludedExerciseIds.add(id);
    renderExerciseExclusions();
    markSettingsChanged();
});
for (const field of [start, weeks]) field.addEventListener('input', invalidatePreview);

form.addEventListener('submit', async event => {
    event.preventDefault();
    if (savingSettings) return;
    savingSettings = true;
    updateSettingsState();
    const version = settingsVersion;
    await run(async () => {
        const fields = new FormData(form);
        const trainingDays = selected('training-days');
        const settings = {
            goal: fields.get('goal'), fitnessLevel: fields.get('fitnessLevel'), trainingLocation: fields.get('trainingLocation'),
            daysPerWeek: trainingDays.length, sessionDurationMinutes: Number(fields.get('sessionDurationMinutes')),
            trainingDays, equipmentIds: selected('equipment'),
            excludedExerciseIds: [...excludedExerciseIds]
        };
        if (!trainingDays.length) throw new Error('Выберите хотя бы один день недели.');
        const saved = await api('/api/training-settings', 'PUT', settings);
        savedSettings = true;
        if (version !== settingsVersion) return 'Сохранены предыдущие параметры. Сохраните новые изменения.';
        populateSettings(saved);
        changedSettings = false;
        invalidatePreview();
        return 'Анкета сохранена.';
    }, event.submitter, 'settings-status');
    savingSettings = false;
    updateSettingsState();
});

async function generatePreview(button) {
    if (generating || savingProgram) return;
    generating = true;
    const version = ++previewVersion;
    const date = start.value;
    const duration = Number(weeks.value);
    $('save-program').disabled = true;
    await run(async () => {
        const query = new URLSearchParams({ startDate: date, weeks: duration });
        const preview = await api('/api/workout-generation/preview?' + query);
        if (version !== previewVersion) return;
        confirmedPreview = { startDate: date, weeks: duration, previewToken: preview.previewToken };
        renderPreview(preview);
        return 'Предпросмотр программы готов.';
    }, button, 'builder-status');
    generating = false;
    $('save-program').disabled = !confirmedPreview;
    updateSettingsState();
}

generateForm.addEventListener('submit', event => {
    event.preventDefault();
    if (changedSettings || !savedSettings || savingSettings) return;
    generatePreview(event.submitter);
});
$('save-program').addEventListener('click', async event => {
    if (!confirmedPreview || savingProgram || generating) return;
    savingProgram = true;
    updateSettingsState();
    await run(async () => {
        const generated = await api('/api/workout-generation', 'POST', confirmedPreview);
        invalidatePreview();
        const url = new URL(location.href);
        url.searchParams.set('programId', generated.programId);
        url.hash = 'calendar';
        history.replaceState(null, '', url);
        $('tab-calendar').click();
        await run(async () => {
            await loadPrograms(generated.programId);
            return 'Программа сохранена.';
        });
        $('tab-calendar').focus();
    }, event.currentTarget, 'save-program-status');
    savingProgram = false;
    updateSettingsState();
});
programs.addEventListener('change', () => run(async () => {
    const url = new URL(location.href);
    url.searchParams.set('programId', programs.value);
    history.replaceState(null, '', url);
    await loadCalendar();
}));
$('calendar-date').addEventListener('change', event => {
    if (!calendarDays.some(day => day.date === event.target.value)) return;
    window.fitgySelectTrainingDay?.(event.target.value);
    $('new-selected-title').focus();
});

weekdays.forEach(([short, name], index) => checkbox($('training-days'), index + 1, short, name));
checkboxes('training-days').forEach(input => { input.checked = [1, 3, 5].includes(Number(input.value)); });
start.value = today;
updateSettingsState();
window.fitgyRenderTraining?.(null);

async function loadSettings() {
    settingsLoadFailed = false;
    updateSettingsState();
    await run(async () => {
        try {
            const [equipment, exerciseCatalog, settings] = await Promise.all([
                api('/api/equipments'),
                api('/api/training-settings/exercise-options').catch(error => {
                    if (error.status !== 404) throw error;
                    throw new Error('Сервер не отдаёт список упражнений для анкеты. Перезапустите FitGy из обновлённого проекта.');
                }),
                api('/api/training-settings').catch(error => {
                    if (error.status !== 404) throw error;
                    return null;
                })
            ]);
            $('equipment').replaceChildren();
            equipment.forEach(item => checkbox($('equipment'), item.id, item.name));
            if (!equipment.length) $('equipment').append(el('p', 'В справочнике пока нет оборудования.', 'field-hint'));
            exerciseOptions.clear();
            for (const exercise of exerciseCatalog) exerciseOptions.set(exercise.id, exercise);
            if (settings) populateSettings(settings);
            else renderExerciseExclusions();
            savedSettings = Boolean(settings);
            settingsReady = true;
            $('settings-fields').disabled = false;
        } catch (error) {
            settingsLoadFailed = true;
            throw error;
        }
    }, $('retry-settings'), 'settings-status');
    updateSettingsState();
}

$('retry-settings').addEventListener('click', loadSettings);
await loadSettings();
await run(() => loadPrograms(params.get('programId')));
