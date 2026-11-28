import { api, el, link, option, localDate, displayDate, workoutStates } from './fitgy-api.js';

const $ = id => document.getElementById(id);
const workoutId = Number(new URLSearchParams(location.search).get('workoutId'));
const editPath = `/api/workout-editing/workouts/${workoutId}`;
const sessionPath = `/api/workout-sessions/workout/${workoutId}`;
let card;
let exerciseCatalog;

async function run(work, button) {
    if (button) button.disabled = true;
    $('notice').textContent = 'Загрузка…';
    try { $('notice').textContent = (await work()) || ''; }
    catch (error) { $('notice').textContent = error.message; }
    finally { if (button) button.disabled = false; }
}

function button(label, action) {
    const control = el('button', label);
    control.type = 'button';
    control.addEventListener('click', () => run(action, control));
    return control;
}

function input(form, labelText, name, value, attributes) {
    const label = el('label', labelText);
    const control = el('input');
    Object.assign(control, { name, value: value ?? '' }, attributes);
    label.append(control);
    form.append(label);
}

function renderExercise(ex, editable, index) {
    const row = el('li');
    const repetitions = ex.repetitionsMax > ex.repetitions ? ex.repetitions + '–' + ex.repetitionsMax : ex.repetitions;
    const effort = ex.repsInReserve == null ? '' : ` · запас ${ex.repsInReserve} повт.`;
    row.append(link(ex.name, `/html/exercises.html?id=${ex.exerciseId}`),
        el('p', `${ex.sets} × ${repetitions}${effort} · отдых ${ex.restSeconds} сек.` +
            (ex.weight == null ? '' : ` · ${ex.weight} кг`), 'muted'));
    if (ex.notes) row.append(el('p', ex.notes, 'muted'));
    if (ex.muscles.length) row.append(el('p', ex.muscles.join(', '), 'muted'));
    if (ex.executionTechnique) {
        const technique = el('details');
        technique.append(el('summary', 'Техника выполнения'), el('p', ex.executionTechnique));
        row.append(technique);
    }
    if (!editable) return row;

    const detail = el('details');
    detail.append(el('summary', 'Изменить нагрузку'));
    const form = el('form', undefined, 'training-form');
    input(form, 'Подходы', 'sets', ex.sets, { type: 'number', min: 1, max: 20, required: true });
    input(form, 'Повторения от', 'repetitions', ex.repetitions, { type: 'number', min: 0, max: 1000, required: true });
    input(form, 'Повторения до', 'repetitionsMax', ex.repetitionsMax,
        { type: 'number', min: ex.repetitions, max: 1000, placeholder: 'Не задано' });
    input(form, 'Запас повторений (RIR)', 'repsInReserve', ex.repsInReserve,
        { type: 'number', min: 0, max: 20, placeholder: 'Не задан' });
    input(form, 'Рабочий вес, кг', 'weight', ex.weight, { type: 'number', min: 0, max: 999999.99, step: '0.01' });
    input(form, 'Отдых, сек.', 'restSeconds', ex.restSeconds, { type: 'number', min: 0, max: 3600, required: true });
    input(form, 'Примечание', 'notes', ex.notes, { maxLength: 1000 });
    form.elements.repetitions.addEventListener('input', () => {
        form.elements.repetitionsMax.min = form.elements.repetitions.value || 0;
    });
    form.append(el('button', 'Сохранить нагрузку'));
    form.addEventListener('submit', event => {
        event.preventDefault();
        run(async () => {
            const fields = form.elements;
            await changeLoad(ex, {
                sets: +fields.sets.value, repetitions: +fields.repetitions.value,
                weight: fields.weight.value === '' ? null : +fields.weight.value,
                restSeconds: +fields.restSeconds.value, notes: fields.notes.value,
                progression: {
                    repetitionsMax: fields.repetitionsMax.value === '' ? null : +fields.repetitionsMax.value,
                    repsInReserve: fields.repsInReserve.value === '' ? null : +fields.repsInReserve.value
                }
            });
            return 'Нагрузка сохранена.';
        }, event.submitter);
    });
    detail.append(form);
    const actions = el('div', undefined, 'quick-links');
    actions.append(link('Заменить', `/html/exercises.html?workoutId=${workoutId}&planId=${ex.planId}`));
    for (const [label, delta] of [['Выше', -1], ['Ниже', 1]]) {
        const next = index + delta;
        if (next < 0 || next >= card.exercises.length) continue;
        actions.append(button(label, async () => {
            const ids = card.exercises.map(item => item.planId);
            [ids[index], ids[next]] = [ids[next], ids[index]];
            await api(editPath + '/exercises/order', 'PUT', { planIds: ids });
            await load();
            return 'Порядок сохранён.';
        }));
    }
    if (card.exercises.length > 1) actions.append(button('Удалить', async () => {
        if (!confirm('Удалить из тренировки упражнение «' + ex.name + '»?')) return;
        await api(editPath + '/exercises/' + ex.planId, 'DELETE');
        await load();
        return 'Упражнение удалено.';
    }));
    row.append(detail, actions);
    return row;
}

async function changeLoad(ex, changes) {
    await api(`${editPath}/exercises/${ex.planId}/load`, 'PUT', {
        sets: ex.sets, repetitions: ex.repetitions, weight: ex.weight, restSeconds: ex.restSeconds,
        isWarmup: ex.isWarmup, notes: ex.notes, ...changes
    });
    await load();
}

function renderPreparation(data) {
    const region = $('preparation');
    region.replaceChildren();
    for (const [label, minutes, items] of [
        ['Разминка', data.warmupMinutes, data.warmup], ['Заминка', data.cooldownMinutes, data.cooldown]
    ]) {
        const list = el('ul');
        list.append(...items.map(item => el('li', item)));
        region.append(el('h3', `${label} · ${minutes} мин.`), list);
    }
    region.append(el('p', data.note, 'muted'));
}

function renderProgression(items, editable) {
    const region = $('progression');
    region.replaceChildren();
    if (!items.length) region.append(el('p', 'Пока нет рекомендаций.', 'muted'));
    for (const item of items) {
        const row = el('div');
        row.append(el('h3', item.exerciseName), el('p', item.reason));
        const exercise = card.exercises.find(ex => ex.planId === item.planId);
        if (editable && exercise && (item.suggestedSets !== item.plannedSets ||
            item.suggestedRepetitions !== item.plannedRepetitions || item.suggestedWeight !== item.plannedWeight)) {
            row.append(el('p', `Предложение: ${item.suggestedSets} × ${item.suggestedRepetitions}, вес ${item.suggestedWeight ?? '—'} кг.`));
            row.append(button('Применить', async () => {
                await changeLoad(exercise, { sets: item.suggestedSets, repetitions: item.suggestedRepetitions, weight: item.suggestedWeight });
                return 'Рекомендация применена.';
            }), button('Оставить текущую нагрузку', () => { row.hidden = true; return 'Текущий план сохранён.'; }));
        }
        region.append(row);
    }
}

async function load() {
    const [workout, preparation, progression, templates] = await Promise.all([
        api(editPath), api(`/api/workout-guidance/workouts/${workoutId}/preparation`),
        api(`/api/workout-guidance/workouts/${workoutId}/progression`), api('/api/workout-templates')
    ]);
    card = workout;
    const editable = !card.sessionStatus && !card.hasResults;
    const state = card.sessionStatus ?? (card.hasResults ? 'Completed' :
        card.status === 'Planned' && card.date < localDate() ? 'Skipped' : card.status);
    $('title').textContent = card.name || `Тренировка №${card.sequenceNumber}`;
    $('summary').textContent = `${displayDate(card.date)} · ${card.durationMinutes} мин. · ${workoutStates[state] ?? state}`;
    $('calendar-link').href = `/html/training.html?programId=${card.workoutProgramId}#calendar`;
    $('move-panel').hidden = !editable;
    $('move').elements.date.value = card.date;
    const actions = $('actions');
    const liveLabel = state === 'Completed' ? 'Посмотреть выполнение' :
        state === 'InProgress' ? 'Продолжить тренировку' : 'Открыть интерактивную тренировку';
    actions.replaceChildren(link(liveLabel, `/html/workout.html?workoutId=${workoutId}`));
    if (editable) actions.append(button('Быстрая отметка «Выполнено»', async () => {
        await api(`${sessionPath}/quick-complete`, 'POST');
        await load();
        return 'Тренировка отмечена выполненной.';
    }));
    if (editable && ['Planned', 'Skipped'].includes(card.status)) {
        const skipping = card.status !== 'Skipped';
        actions.append(button(skipping ? 'Отметить пропуск' : 'Отменить отметку пропуска', async () => {
            await api(`${editPath}/skipped`, 'PUT', { skipped: skipping });
            await load();
            return skipping ? 'Пропуск отмечен.' : 'Отметка пропуска отменена.';
        }));
    }
    if (card.completionMode === 'Quick') actions.append(button('Отменить быструю отметку', async () => {
        await api(`${sessionPath}/undo-quick-complete`, 'POST');
        await load();
        return 'Быстрая отметка отменена.';
    }));
    $('exercises').replaceChildren(...card.exercises.map((ex, index) => renderExercise(ex, editable, index)));
    $('add-exercise-panel').hidden = !editable;
    if (editable && $('add-exercise-panel').open) await fillExerciseOptions();
    renderPreparation(preparation);
    renderProgression(progression, editable);
    const templateForm = $('apply-template');
    templateForm.elements.template.replaceChildren(option('', 'Выберите шаблон'),
        ...templates.map(template => option(template.id, template.name)));
    templateForm.hidden = !editable || !templates.length;
    $('save-template').hidden = !card.exercises.length;
    $('workout-card').hidden = false;
}

async function fillExerciseOptions() {
    exerciseCatalog ??= await api('/api/exercise-library');
    const used = new Set(card.exercises.map(item => item.exerciseId));
    $('add-exercise-form').elements.exerciseId.replaceChildren(option('', 'Выберите упражнение'),
        ...exerciseCatalog.filter(item => item.status.toLowerCase() === 'active' && !used.has(item.id))
            .map(item => option(item.id, item.name)));
}

$('add-exercise-panel').addEventListener('toggle', () => {
    if (card && $('add-exercise-panel').open) run(fillExerciseOptions);
});
$('add-exercise-form').addEventListener('submit', event => {
    event.preventDefault();
    const exerciseId = +event.currentTarget.elements.exerciseId.value;
    run(async () => {
        await api(editPath + '/exercises', 'POST', { exerciseId });
        await load();
        return 'Упражнение добавлено. Можно изменить подходы, повторения и вес.';
    }, event.submitter);
});

$('move').addEventListener('submit', event => {
    event.preventDefault();
    run(async () => {
        await api(`${editPath}/reschedule`, 'PUT', { date: event.currentTarget.elements.date.value });
        await load();
        return 'Дата изменена.';
    }, event.submitter);
});
$('save-template').addEventListener('submit', event => {
    event.preventDefault();
    const form = event.currentTarget;
    run(async () => {
        await api('/api/workout-templates/from-workout', 'POST', { workoutId, name: form.elements.name.value });
        form.reset();
        await load();
        return 'Шаблон сохранён.';
    }, event.submitter);
});
$('apply-template').addEventListener('submit', event => {
    event.preventDefault();
    const templateId = event.currentTarget.elements.template.value;
    if (!confirm('Заменить все упражнения этого занятия выбранным шаблоном?')) return;
    run(async () => {
        await api(`/api/workout-templates/${templateId}/apply/${workoutId}`, 'POST');
        await load();
        return 'Шаблон применён.';
    }, event.submitter);
});
if (Number.isSafeInteger(workoutId) && workoutId > 0) await run(load);
else $('notice').textContent = 'Откройте занятие из календаря.';
