import { api, el, link, option } from './fitgy-api.js';

const $ = id => document.getElementById(id);
const params = new URLSearchParams(location.search);
const workoutId = Number(params.get('workoutId'));
const planId = Number(params.get('planId'));
const choosing = Number.isSafeInteger(workoutId) && workoutId > 0 && Number.isSafeInteger(planId) && planId > 0;
const editPath = '/api/workout-editing/workouts/' + workoutId + '/exercises/' + planId;
const returnPath = '/html/workout-edit.html?workoutId=' + workoutId;
const fields = {
    search: 'search', muscle: 'muscleId', equipment: 'equipmentId',
    'muscle-group': 'muscleGroupId', level: 'difficultyLevel'
};
const levels = { beginner: 'Начальный', intermediate: 'Средний', advanced: 'Продвинутый' };
const normalize = text => text.trim().toLocaleLowerCase('ru').replaceAll('ё', 'е');
const storageKey = 'fitgy-exercise-favorites';
let favorites = new Set();
try {
    const saved = JSON.parse(localStorage.getItem(storageKey) || '[]');
    if (Array.isArray(saved)) favorites = new Set(saved);
} catch { /* The list still works without storage. */ }
let catalog = [], results = [], media = new Map(), allowed = null, timer, version = 0;
const section = $('exercise-detail');
const detail = $('detail');
const filters = $('filter-set');
const favorite = $('detail-favorite');
const favoriteStatus = $('detail-favorite-status');
let detailTrigger = null;

function imageFor(src, alt = '', lazy = true) {
    const image = el('img');
    image.alt = alt;
    image.src = src;
    if (lazy) image.loading = 'lazy';
    return image;
}

function assetFor(exercise) {
    return media.get(normalize(exercise.name)) ?? media.get(exercise.canonicalName);
}
function uniqueDisplay(items) {
    const byName = new Map();
    for (const item of items) {
        const name = normalize(item.name);
        const key = item.canonicalName ?? name;
        if (!byName.has(key) || key === name) byName.set(key, item);
    }
    return [...byName.values()];
}

function render() {
    const list = uniqueDisplay(results.filter(exercise => !$('favorites-only').checked || favorites.has(exercise.id)));
    if ($('sort').value === 'difficulty') {
        const rank = level => ['beginner', 'intermediate', 'advanced'].indexOf(level);
        list.sort((a, b) => (rank(a.difficultyLevel) + 4) % 4 - (rank(b.difficultyLevel) + 4) % 4 ||
            a.name.localeCompare(b.name, 'ru'));
    }
    $('results').replaceChildren();
    $('result-count').textContent = 'Упражнений: ' + list.length;
    for (const exercise of list) {
        const button = el('button', undefined, 'ex-exercise');
        button.type = 'button';
        const asset = assetFor(exercise);
        if (asset?.image) {
            const image = imageFor(asset.image);
            image.addEventListener('error', () => image.remove(), { once: true });
            button.append(image);
        }
        const copy = el('div');
        copy.append(el('h3', exercise.name));
        const primary = exercise.muscles.find(muscle => muscle.isPrimary)?.name;
        const equipment = exercise.equipment.map(item => item.name).join(', ');
        const summary = [primary, equipment || (exercise.isBodyweight ? 'Без оборудования' : ''),
            levels[exercise.difficultyLevel] ?? exercise.difficultyLevel].filter(Boolean).join(' · ');
        if (summary) copy.append(el('p', summary));
        button.append(copy);
        button.setAttribute('aria-haspopup', 'dialog');
        button.onclick = () => openDetail(exercise, button);
        $('results').append(button);
    }
    if (!list.length) $('results').append(el('p', 'Упражнения не найдены. Измените фильтры или сбросьте их.', 'ex-empty'));
}

function nameList(names, className) {
    const list = el('ul', undefined, className);
    const items = new Set(names.map(name => name?.trim()).filter(Boolean));
    list.append(...[...items].map(name => el('li', name)));
    return list;
}

function exerciseFacts(exercise) {
    const facts = el('aside', undefined, 'ex-detail-facts');
    const muscles = el('section', undefined, 'ex-detail-fact');
    muscles.append(el('h3', 'Работающие мышцы'));
    const groups = [
        { title: 'Основные', primary: true },
        { title: 'Дополнительные', primary: false }
    ];
    for (const { title, primary } of groups) {
        const group = nameList(exercise.muscles.filter(muscle => muscle.isPrimary === primary)
            .map(muscle => muscle.name), 'ex-muscle-list');
        if (group.childElementCount === 0) continue;
        if (primary) group.classList.add('ex-muscle-list-primary');
        muscles.append(el('h4', title), group);
    }
    if (muscles.childElementCount === 1) muscles.append(el('p', 'Пока не указаны.'));

    const equipment = el('section', undefined, 'ex-detail-fact');
    equipment.append(el('h3', 'Оборудование'));
    const items = nameList(exercise.equipment.map(item => item.name), 'ex-equipment-list');
    if (items.childElementCount) equipment.append(items);
    else equipment.append(el('p', exercise.isBodyweight ? 'Без оборудования' : 'Пока не указано.'));
    facts.append(muscles, equipment);
    return facts;
}

function exerciseMedia(exercise, asset) {
    const figure = el('figure', undefined, 'ex-detail-media');
    const showImage = () => {
        if (!asset.image) {
            figure.remove();
            return;
        }
        const image = imageFor(asset.image, 'Иллюстрация упражнения «' + exercise.name + '»', false);
        image.addEventListener('error', () => figure.remove(), { once: true });
        figure.replaceChildren(image, el('figcaption',
            asset.generated ? 'Иллюстрация, созданная ИИ' : 'Иллюстрация из архива FitGy'));
    };
    if (!asset.video) {
        showImage();
        return figure;
    }
    const video = el('video');
    video.controls = true;
    video.playsInline = true;
    video.preload = 'metadata';
    video.setAttribute('aria-label', 'Выполнение упражнения «' + exercise.name + '»');
    if (asset.image) video.poster = asset.image;
    video.addEventListener('error', showImage, { once: true });
    video.src = asset.video;
    figure.append(video);
    return figure;
}

function exerciseTechnique(text) {
    const block = el('section', undefined, 'ex-detail-technique');
    block.append(el('h3', 'Техника выполнения'));
    const instructions = text?.trim();
    if (!instructions) {
        block.append(el('p', 'Техника пока не добавлена.', 'ex-detail-prose'));
        return block;
    }
    const markers = [...instructions.matchAll(/(?:^|\n[ \t]*)(\d+)[.)][ \t]+/g)];
    if (markers.length > 1 && markers[0].index === 0) {
        const list = el('ol', undefined, 'ex-technique-steps');
        for (const [index, marker] of markers.entries()) {
            const step = instructions.slice(marker.index + marker[0].length, markers[index + 1]?.index).trim();
            const item = el('li', step);
            item.value = Number(marker[1]);
            list.append(item);
        }
        block.append(list);
    } else {
        block.append(el('p', instructions, 'ex-detail-prose'));
    }
    return block;
}

function openDetail(exercise, trigger = null) {
    const asset = assetFor(exercise);
    $('exercise-title').textContent = exercise.name;
    const level = exercise.difficultyLevel?.trim() || '';
    const difficulty = $('exercise-difficulty');
    const levelLabel = levels[level.toLowerCase()];
    difficulty.textContent = levelLabel ? levelLabel + ' уровень' : level;
    difficulty.hidden = !level;
    difficulty.dataset.level = level.toLowerCase();
    detailTrigger = trigger;
    favoriteStatus.textContent = '';

    function updateFavorite() {
        const saved = favorites.has(exercise.id);
        favorite.title = saved ? 'Убрать из избранного' : 'Добавить в избранное';
        favorite.setAttribute('aria-pressed', String(saved));
    }
    favorite.onclick = () => {
        if (favorites.has(exercise.id)) favorites.delete(exercise.id);
        else favorites.add(exercise.id);
        try {
            localStorage.setItem(storageKey, JSON.stringify([...favorites]));
            favoriteStatus.textContent = '';
        } catch {
            favoriteStatus.textContent = 'Браузер заблокировал сохранение. Выбор действует до закрытия страницы.';
        }
        updateFavorite();
        if ($('favorites-only').checked) render();
    };
    updateFavorite();

    const layout = el('div', undefined, 'ex-detail-layout');
    const content = el('div', undefined, 'ex-detail-main');
    const description = exercise.description?.trim() || asset?.description?.trim();
    if (description) content.append(el('p', description, 'ex-detail-summary ex-detail-prose'));
    if (asset?.image || asset?.video) content.append(exerciseMedia(exercise, asset));
    content.append(exerciseTechnique(exercise.executionTechnique?.trim() || asset?.technique));
    layout.append(content, exerciseFacts(exercise));
    detail.replaceChildren(layout);

    if (choosing) {
        const replace = el('button', 'Заменить упражнение', 'ex-replace');
        replace.type = 'button';
        const status = el('p', undefined, 'ex-detail-status');
        status.setAttribute('role', 'status');
        replace.onclick = async () => {
            replace.disabled = true;
            status.textContent = '';
            try {
                await api(editPath + '/replace', 'PUT', { exerciseId: exercise.id });
                location.assign(returnPath);
            } catch (error) {
                status.textContent = error.message;
                replace.disabled = false;
            }
        };
        const actions = el('footer', undefined, 'ex-detail-footer');
        actions.append(replace, status);
        detail.append(actions);
    }
    if (!section.open) section.showModal();
    section.querySelector('.ex-detail-scroll').scrollTop = 0;
    const url = new URL(location.href);
    url.searchParams.set('id', exercise.id);
    history.replaceState(null, '', url);
}

async function load() {
    if (choosing && !allowed) return;
    const request = ++version;
    const query = new URLSearchParams();
    for (const [id, field] of Object.entries(fields)) {
        if ($(id).value.trim()) query.set(field, $(id).value.trim());
    }
    if ($('primary').checked) query.set('primaryOnly', 'true');
    $('status').textContent = 'Загрузка…';
    try {
        const items = query.size ? await api('/api/exercise-library?' + query) : catalog;
        if (request !== version) return;
        results = choosing ? items.filter(ex => allowed.has(ex.id)) : items;
        $('status').textContent = '';
        render();
    } catch (error) {
        if (request === version) $('status').textContent = error.message;
    }
}

$('detail-close').onclick = () => section.close();
section.addEventListener('close', () => {
    detail.querySelector('video')?.pause();
    const url = new URL(location.href);
    url.searchParams.delete('id');
    history.replaceState(null, '', url);
    (detailTrigger?.isConnected ? detailTrigger : $('search')).focus({ preventScroll: true });
});
$('filter-toggle').onclick = () => {
    const open = filters.classList.toggle('open');
    $('filter-toggle').setAttribute('aria-expanded', String(open));
};
$('reset-filters').onclick = () => {
    clearTimeout(timer);
    for (const id of Object.keys(fields)) $(id).value = '';
    $('primary').checked = false;
    $('favorites-only').checked = false;
    $('sort').value = 'name';
    load();
};
$('search').oninput = () => {
    clearTimeout(timer);
    version++;
    timer = setTimeout(load, 180);
};
for (const id of ['muscle', 'equipment', 'muscle-group', 'level', 'primary']) $(id).onchange = load;
$('sort').onchange = $('favorites-only').onchange = render;

api('/api/auth/me').then(me => { $('account-name').textContent = me.login || 'Профиль'; }).catch(() => { });
try {
    if (choosing) {
        $('selection-mode').hidden = false;
        $('selection-mode').append('Выберите совместимую замену. ', link('К тренировке', returnPath));
        const alternatives = await api(editPath + '/alternatives?limit=50');
        allowed = new Set(alternatives.map(item => item.exerciseId));
    }
    const [muscles, equipment, groups, exercises, assets] = await Promise.all([
        api('/api/muscles'), api('/api/equipments'), api('/api/muscle-groups'), api('/api/exercise-library'),
        api('/catalog/exercises.json').catch(() => [])
    ]);
    catalog = exercises;
    media = new Map(assets.map(record => [normalize(record.name), record]));
    for (const [id, items] of [['muscle', muscles], ['equipment', equipment], ['muscle-group', groups]]) {
        $(id).append(...items.sort((a, b) => a.name.localeCompare(b.name, 'ru')).map(item => option(item.id, item.name)));
    }
    const availableLevels = new Set(catalog.map(ex => ex.difficultyLevel).filter(Boolean));
    $('level').append(...[...availableLevels].map(level => option(level, levels[level] ?? level)));
    if (params.has('muscleId')) $('muscle').value = params.get('muscleId');
    await load();
    const requested = results.find(ex => ex.id === Number(params.get('id')));
    if (requested) openDetail(requested);
} catch (error) {
    $('status').textContent = error.message;
    $('result-count').textContent = 'Справочник недоступен';
}

