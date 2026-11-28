import { api, el, link, option, localDate, displayDate } from './fitgy-api.js';

const $ = id => document.getElementById(id);
const today = localDate();
const form = $('settings-form');
const generateForm = $('generate-form');
const start = generateForm.elements.startDate;
const weeks = generateForm.elements.weeks;
const deload = generateForm.elements.deload;
const scheme = generateForm.elements.scheme;
const schemes = {
    auto: { min: 1, max: 7, hint: 'По выбранным дням, уровню и оборудованию.' },
    'full-body': { min: 1, max: 3, hint: 'Всё тело за занятие. От 1 до 3 дней в неделю.' },
    'upper-lower': { min: 2, max: 7, hint: 'Чередование верха и низа. От 2 дней, удобно при 4.' },
    'push-pull-legs': { min: 3, max: 7, hint: 'Жим, тяга и ноги в разные дни. От 3 дней в неделю.' }
};
const programs = $('programs');
const params = new URLSearchParams(location.search);
let confirmedPreview;
let previewVersion = 0;
let settingsVersion = 0;
let settingsReady = false;
let savingSettings = false;
let savedSettings = false;
let generating = false;
let savingProgram = false;
let calendarVersion = 0;
let changedSettings = false;
let statusVersion = 0;
let customChoices;
let calendarDays = [];
let savedTemplates = [];
const weekdays = [
    ['Пн', 'Понедельник'], ['Вт', 'Вторник'], ['Ср', 'Среда'], ['Чт', 'Четверг'],
    ['Пт', 'Пятница'], ['Сб', 'Суббота'], ['Вс', 'Воскресенье']
];
const plural = new Intl.PluralRules('ru');
const volumeNumber = new Intl.NumberFormat('ru-RU');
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
        if (notice.dataset.version === version) setNotice(notice, result, 'success');
    } catch (error) {
        if (notice.dataset.version === version) {
            setNotice(notice, error.message, 'error');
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

function populateSettings(settings) {
    for (const name of ['goal', 'fitnessLevel', 'sessionDurationMinutes'])
        form.elements[name].value = settings[name];
    form.elements.trainingLocation.value = settings.trainingLocation ?? 'home';
    form.elements.restrictions.value = settings.restrictions.join('\n');
    for (const [id, values] of [['training-days', settings.trainingDays], ['equipment', settings.equipmentIds]])
        checkboxes(id).forEach(input => { input.checked = values.includes(Number(input.value)); });
}

function updateSettingsState() {
    const count = selected('training-days').length;
    const selectedScheme = schemes[scheme.value];
    const matchesScheme = count >= selectedScheme.min && count <= selectedScheme.max;
    $('scheme-hint').textContent = selectedScheme.hint;
    $('weekday-count').textContent = count
        ? `${countLabel(count, 'тренировка', 'тренировки', 'тренировок')} в неделю`
        : 'Выберите хотя бы один день.';
    $('builder-readiness').textContent = !settingsReady ? 'Для подбора нужна сохранённая анкета.' :
        changedSettings || !savedSettings ? 'Сначала сохраните анкету тренировок.' :
            !matchesScheme ? 'Для этой схемы измените число дней в анкете или выберите другую схему.' :
                'План будет составлен по сохранённой анкете.';
    $('jump-to-builder').hidden = !settingsReady || !savedSettings || changedSettings || savingSettings;
    $('save-settings').disabled = !settingsReady || savingSettings || (!changedSettings && savedSettings);
    $('preview-program').disabled = !settingsReady || !savedSettings || changedSettings || savingSettings || generating || savingProgram || !matchesScheme;
}

function renderPlannedDay(day) {
    const date = previewDate.format(new Date(day.date + 'T12:00:00'));
    if (day.type === 'Rest') return el('p', `${date} · День отдыха`, 'preview-rest-day');

    const detail = el('details', undefined, 'preview-day');
    const summary = el('summary');
    const heading = el('span', undefined, 'preview-day-heading');
    heading.append(el('strong', day.title || `Тренировка №${day.sequenceNumber}`),
        el('span', [date, `${day.durationMinutes} мин`, day.phase].filter(Boolean).join(' · ')));
    summary.append(heading);
    const content = el('div', undefined, 'preview-day-content');
    if (day.warmup) content.append(el('p', day.warmup, 'preview-warmup'));
    const list = el('ol', undefined, 'preview-exercises');
    for (const exercise of day.exercises) {
        const maximum = exercise.repetitionsMax;
        const reps = maximum > exercise.repetitions ? `${exercise.repetitions}–${maximum}` : exercise.repetitions;
        const reserve = exercise.repsInReserve;
        const prescription = [
            `${exercise.sets} × ${reps}`, `отдых ${exercise.restSeconds} с`,
            Number.isInteger(reserve) ? `повторений в запасе: ${reserve}` : ''
        ].filter(Boolean).join(' · ');
        const item = el('li', undefined, 'preview-exercise');
        const items = el('div');
        items.append(el('strong', exercise.name), el('span', prescription));
        item.append(items);
        if (exercise.pattern || exercise.notes)
            item.append(el('small', [exercise.pattern, exercise.notes].filter(Boolean).join(' · ')));
        list.append(item);
    }
    content.append(list);
    detail.append(summary, content);
    return detail;
}

function renderWeeklyVolume(volume) {
    $('preview-volume').hidden = !volume?.length;
    $('preview-volume').open = false;
    const target = $('preview-volume-weeks');
    target.replaceChildren();
    for (const { week, groups } of volume ?? []) {
        const column = el('div', undefined, 'volume-week');
        const list = el('dl');
        for (const group of groups) {
            const direct = `${volumeNumber.format(group.directSets)} прямых`;
            const indirect = `${volumeNumber.format(group.indirectSets)} косвенных`;
            const sets = el('dd', `${direct} · ${indirect}`);
            if (Number.isInteger(group.exposures))
                sets.append(el('small', countLabel(group.exposures, 'занятие', 'занятия', 'занятий')));
            list.append(el('dt', group.name), sets);
        }
        column.append(el('h4', `Неделя ${week}`), list);
        target.append(column);
    }
}

function renderPreview(preview) {
    const summary = [
        preview.scheme,
        `${displayDate(preview.startDate)} — ${displayDate(preview.endDate)}`,
        countLabel(preview.trainingDaysCount, 'тренировка', 'тренировки', 'тренировок'),
        countLabel(preview.restDaysCount, 'день отдыха', 'дня отдыха', 'дней отдыха')
    ];
    $('preview-summary').textContent = summary.filter(Boolean).join(' · ');
    const warnings = preview.warnings ?? [];
    $('preview-warnings').hidden = !warnings.length;
    $('preview-warning-list').replaceChildren(...warnings.map(warning => el('li', warning)));
    renderWeeklyVolume(preview.weeklyVolume);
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
    updateTemplateSchedule();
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
    updateTemplateSchedule();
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

async function loadMissed() {
    const missed = await api(`/api/workout-guidance/missed?asOf=${today}`);
    const target = $('missed');
    target.replaceChildren();
    for (const item of missed) {
        const row = el('div', undefined, 'workout-item');
        const detail = el('div');
        detail.append(link(displayDate(item.originalDate), `/html/workout-edit.html?workoutId=${item.workoutId}`), el('p', item.reason));
        row.append(detail);
        if (item.suggestedDate) {
            const move = el('button', `Перенести на ${displayDate(item.suggestedDate)}`, 'outline-button');
            move.addEventListener('click', () => run(async () => {
                await api(`/api/workout-guidance/workouts/${item.workoutId}/recover`, 'POST', { date: item.suggestedDate });
                await Promise.all([loadMissed(), loadCalendar()]);
                return 'Тренировка перенесена.';
            }, move));
            row.append(move);
        }
        target.append(row);
    }
    if (!missed.length) target.append(el('p', 'Пропущенных тренировок нет.', 'muted'));
}

async function loadTemplates() {
    const templates = await api('/api/workout-templates');
    savedTemplates = templates;
    updateTemplateSchedule();
    const target = $('template-list');
    target.replaceChildren();
    if (!templates.length) target.append(el('p', 'Сохранённых шаблонов пока нет.', 'muted'));
    for (const template of templates) {
        const row = el('details');
        row.append(el('summary', template.name));
        row.addEventListener('toggle', async () => {
            if (!row.open || row.children.length > 1) return;
            await run(async () => {
                const detail = await api(`/api/workout-templates/${template.id}`);
                const exercises = el('ol');
                for (const ex of detail.exercises) exercises.append(el('li',
                    `${ex.exerciseName} · ${ex.sets} × ${ex.repetitions} · вес ${ex.weight ?? '—'} кг · отдых ${ex.restSeconds} сек.`));
                row.append(exercises);
            });
        });
        target.append(row);
    }
}

function updateTemplateSchedule() {
    const form = $('schedule-template');
    const restDays = calendarDays.filter(day => day.type === 'Rest');
    form.hidden = !savedTemplates.length || !restDays.length;
    form.elements.template.replaceChildren(...savedTemplates.map(template => option(template.id, template.name)));
    form.elements.date.replaceChildren(...restDays.map(day => option(day.date, displayDate(day.date))));
}

$('schedule-template').addEventListener('submit', event => {
    event.preventDefault();
    const form = event.currentTarget;
    run(async () => {
        const result = await api(`/api/workout-templates/${form.elements.template.value}/schedule`, 'POST', {
            programId: Number(programs.value), date: form.elements.date.value,
            durationMinutes: Number(form.elements.duration.value)
        });
        location.assign(`/html/workout-edit.html?workoutId=${result.workoutId}`);
    }, event.submitter);
});

function addExercise() {
    const target = $('custom-exercises');
    if (target.children.length >= 30) throw new Error('В шаблон можно добавить до 30 упражнений.');
    const row = el('fieldset');
    row.append(el('legend', 'Упражнение'));
    const choice = el('select');
    choice.name = 'exerciseId';
    choice.required = true;
    choice.append(option('', 'Выберите упражнение'), ...customChoices.map(item => option(item.id, item.name)));
    const label = el('label', 'Название');
    label.append(choice);
    row.append(label);
    for (const [name, text, min, max, step, value, required] of [
        ['sets', 'Подходы', 1, 20, 1, 3, true],
        ['repetitions', 'Повторения', 0, 1000, 1, 10, true],
        ['weight', 'Вес, кг', 0, 999999.99, 0.01, '', false],
        ['restSeconds', 'Отдых, сек.', 0, 3600, 1, 60, true]
    ]) {
        const fieldLabel = el('label', text);
        const field = el('input');
        Object.assign(field, { name, type: 'number', min, max, step, value, required });
        fieldLabel.append(field);
        row.append(fieldLabel);
    }
    const remove = el('button', 'Убрать упражнение', 'outline-button');
    remove.type = 'button';
    remove.addEventListener('click', () => row.remove());
    row.append(remove);
    target.append(row);
}

$('add-exercise').addEventListener('click', event => run(async () => {
    customChoices ??= (await api('/api/exercise-library')).filter(item => item.status.toLowerCase() === 'active');
    if (!customChoices.length) throw new Error('В справочнике нет активных упражнений.');
    addExercise();
}, event.currentTarget));
$('custom-form').addEventListener('submit', event => {
    event.preventDefault();
    const form = event.currentTarget;
    run(async () => {
        const exercises = [...$('custom-exercises').children].map(row => Object.fromEntries(
            [...row.querySelectorAll('input, select')].map(input => [input.name, input.value === '' ? null : Number(input.value)])));
        if (!exercises.length) throw new Error('Добавьте хотя бы одно упражнение.');
        await api('/api/workout-templates', 'POST', { name: form.elements.name.value, exercises });
        form.reset();
        $('custom-exercises').replaceChildren();
        $('custom-template').open = false;
        await loadTemplates();
        return 'Шаблон сохранён.';
    }, event.submitter);
});

form.addEventListener('input', () => {
    settingsVersion++;
    changedSettings = true;
    setNotice($('settings-status'), '', '');
    invalidatePreview();
    updateSettingsState();
});
for (const field of [start, weeks, deload, scheme]) {
    field.addEventListener('input', () => {
        deload.disabled = Number(weeks.value) === 1;
        if (deload.disabled) deload.checked = false;
        updateSettingsState();
        invalidatePreview();
    });
}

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
            restrictions: form.elements.restrictions.value.split('\n').map(value => value.trim()).filter(Boolean)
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

async function generatePreview(button, variant = 0) {
    if (generating || savingProgram) return;
    generating = true;
    const statusId = variant ? 'save-program-status' : 'builder-status';
    const version = ++previewVersion;
    const date = start.value;
    const duration = Number(weeks.value);
    const withDeload = deload.checked;
    const chosenScheme = scheme.value;
    $('save-program').disabled = true;
    await run(async () => {
        const query = new URLSearchParams({ startDate: date, weeks: duration, variant, deload: withDeload, scheme: chosenScheme });
        const preview = await api('/api/workout-generation/preview?' + query);
        if (version !== previewVersion) return;
        confirmedPreview = { startDate: date, weeks: duration, variant, deload: withDeload,
            scheme: chosenScheme, previewToken: preview.previewToken };
        renderPreview(preview);
    }, button, statusId);
    generating = false;
    $('save-program').disabled = !confirmedPreview;
    updateSettingsState();
}

generateForm.addEventListener('submit', event => {
    event.preventDefault();
    if (changedSettings || !savedSettings || savingSettings) return;
    generatePreview(event.submitter);
});
$('regenerate-program').addEventListener('click', event => {
    if (confirmedPreview) generatePreview(event.currentTarget, confirmedPreview.variant + 1);
});
$('save-program').addEventListener('click', async event => {
    if (!confirmedPreview || savingProgram || generating) return;
    savingProgram = true;
    $('regenerate-program').disabled = true;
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
    $('regenerate-program').disabled = false;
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

await run(async () => {
    const [equipment, settings] = await Promise.all([
        api('/api/equipments'),
        api('/api/training-settings').catch(error => {
            if (error.status !== 404) throw error;
            return null;
        })
    ]);
    equipment.forEach(item => checkbox($('equipment'), item.id, item.name));
    if (!equipment.length) $('equipment').append(el('p', 'В справочнике пока нет оборудования.', 'field-hint'));
    if (settings) populateSettings(settings);
    savedSettings = Boolean(settings);
    settingsReady = true;
    $('settings-fields').disabled = false;
    updateSettingsState();
    await Promise.all([loadPrograms(params.get('programId')), loadMissed(), loadTemplates()]);
});
updateSettingsState();

