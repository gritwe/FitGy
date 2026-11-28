import { api, el, link, option } from './fitgy-api.js';

const $ = id => document.getElementById(id);
const macroFields = [
    ['calories', 'Калории, ккал', 'number'], ['proteins', 'Белки, г', 'number'],
    ['fats', 'Жиры, г', 'number'], ['carbohydrates', 'Углеводы, г', 'number']
];
const identity = [['name', 'Название']];
const core = [...identity, ['description', 'Описание', 'textarea']];
const catalogs = {
    users: { label: 'Пользователи', path: '/api/admin/users' },
    products: { label: 'Продукты', path: '/api/product-foods', fields: [...identity, ['category', 'Категория'], ...macroFields] },
    recipes: { label: 'Рецепты', path: '/api/recepts', fields: [
        ...core, ['cookingMethod', 'Приготовление', 'textarea'], ['cookingTimeMinutes', 'Минуты приготовления', 'int'],
        ['servings', 'Порций', 'int', true], ['sourceCategory', 'Категория', 'text', true], ...macroFields
    ] },
    exercises: { label: 'Упражнения', path: '/api/exercises', fields: [
        ...core, ['executionTechnique', 'Техника выполнения', 'textarea'],
        ['difficultyLevel', 'Сложность'], ['status', 'Статус (active или inactive)'],
        ['movementType', 'Тип движения', 'text', true], ['loadType', 'Тип нагрузки', 'text', true],
        ['isBodyweight', 'С собственным весом', 'checkbox'], ['primaryMuscleIds', 'Основные мышцы', 'multi', true, 'muscles'],
        ['secondaryMuscleIds', 'Дополнительные мышцы', 'multi', true, 'muscles'], ['equipmentIds', 'Оборудование', 'multi', true, 'equipment']
    ] },
    muscles: { label: 'Мышцы', path: '/api/muscles', fields: [...core, ['location', 'Расположение'], ['muscleGroupId', 'Группа мышц', 'select', false, 'groups']] },
    groups: { label: 'Группы мышц', path: '/api/muscle-groups', fields: [...core, ['location', 'Расположение']] },
    equipment: { label: 'Оборудование', path: '/api/equipments', fields: [...core, ['type', 'Тип']] },
    anatomy: { label: 'Связи 3D-модели', path: '/api/muscle-model/catalog' }
};

const sectionIcons = {
    users:'user-round',products:'apple',recipes:'chef-hat',exercises:'dumbbell',groups:'layers',muscles:'biceps-flexed',equipment:'settings',anatomy:'box'
};
const icons = {
    'user-round':'<circle cx="12" cy="8" r="4"/><path d="M4 21v-2a8 8 0 0 1 16 0v2z"/>',
    apple:'<path d="M12 6c-5-5-11-1-10 6s5 10 10 8c5 2 9-1 10-8S17 1 12 6Z"/><path d="M12 6c1-3 3-4 6-4"/>',
    'chef-hat':'<path d="M5 15a5 5 0 0 1 1-9 6 6 0 0 1 11 0 5 5 0 0 1 2 9v6H5z"/><path d="M5 16h14"/>',
    dumbbell:'<path d="M3 9v6m3-9v12m12-12v12m3-9v6M6 12h12"/>',
    layers:'<path d="m12 2 10 6-10 6L2 8zM2 12l10 6 10-6M2 16l10 6 10-6"/>',
    'biceps-flexed':'<path d="M5 19c-2-3 0-8 3-8 2 0 2 2 4 2l1-4c-3-1-2-5 1-5 3 0 3 4 2 6 3 1 6 3 5 7-1 4-5 5-9 5H7z"/>',
    settings:'<circle cx="12" cy="12" r="3"/><path d="M10 2h4l1 3 3 1 3-1 2 4-2 3 1 3-1 3-4 2-3-2-3 1-2 3H9l-1-3-3-1-3 1-1-4 2-3-1-3 1-3 4-2 3 2 3-1z"/>',
    box:'<path d="m12 2 9 5v10l-9 5-9-5V7zM3 7l9 5 9-5m-9 5v10"/>',
    edit:'<path d="m3 17 1 4 4-1L21 7l-4-4zM14 6l4 4"/>',
    muscle:'<path d="M8 3c-2 1-4 3-4 6v5l3 7m9-18c2 1 4 3 4 6v5l-3 7M8 10h8m-8 4h8"/>'
};
function svg(name, cssClass='') {
    const span = document.createElement('span');
    span.className = cssClass;
    span.innerHTML = `<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linejoin="round" stroke-linecap="round" stroke-width="1.8">${icons[name] ?? icons.box}</svg>`;
    return span;
}
let page = 1;
let cachedRows = [];
let referenceData = { muscles:[], groups:[], equipment:[] };
let sortMode = 'name';
let listPageSize = matchMedia('(max-width: 900px)').matches ? 5 : 7;
$('page-size').value = String(listPageSize);

let revision = 0;
let editorRevision = 0;
let categories = [];
const editor = $('editor');
const additional = $('additional');
const current = () => $('section').value;
const notice = message => { $('notice').textContent = message; };

async function run(work, button) {
    if (button) button.disabled = true;
    notice('Загрузка…');
    try { notice((await work()) || ''); }
    catch (error) { notice(error.message); }
    finally { if (button) button.disabled = false; }
}

function action(label, work) {
    const button = el('button', label);
    button.type = 'button';
    button.addEventListener('click', () => run(work, button));
    return button;
}

function field(name, title, type = 'text', optional = false, source, value, choices = {}) {
    const label = el('label', title);
    const input = el(type === 'textarea' ? 'textarea' : ['select', 'multi'].includes(type) ? 'select' : 'input');
    input.name = name;
    input.required = !optional && type !== 'checkbox';
    if (input.tagName === 'SELECT') {
        input.multiple = type === 'multi';
        if (!input.multiple) input.append(option('', 'Выберите'));
        for (const item of choices[source] ?? []) {
            const itemOption = option(item.id, item.name);
            itemOption.selected = input.multiple ? (value ?? []).includes(item.id) : item.id === value;
            input.append(itemOption);
        }
    } else if (type === 'checkbox') {
        input.type = 'checkbox';
        input.checked = Boolean(value);
    } else {
        if (input.tagName === 'INPUT') input.type = type === 'int' ? 'number' : type;
        if (['int','number'].includes(type)) { input.min = '0'; input.step = type === 'int' ? '1' : '0.001'; }
        input.value = value ?? '';
    }
    label.append(input);
    return label;
}

function read(input, type) {
    if (type === 'checkbox') return input.checked;
    if (type === 'multi') return [...input.selectedOptions].map(item => Number(item.value));
    if (['int','number','select'].includes(type)) return input.value === '' ? null : Number(input.value);
    return input.value.trim();
}

function hideEditor() {
    editorRevision++;
    $('editor-panel').hidden = true;
}

const exercisePictures = [
    [/присед|squat/i, '/img/exercises/squat.webp'],
    [/выпад|lunge/i, '/img/exercises/lunge.webp'],
    [/румын|станов|тяга/i, '/img/exercises/deadlift.webp'],
    [/отжим|push/i, '/img/exercises/step-down.webp'],
    [/подтяг|турник|pull/i, '/img/exercises/muscles.webp'],
    [/жим|press/i, '/img/exercises/step-up.webp']
];
function pictureFor(name) { return exercisePictures.find(([re]) => re.test(name))?.[1] ?? '/img/exercises/muscles.webp'; }
function groupFor(item) {
    const muscles = (item.primaryMuscleIds ?? []).map(id => referenceData.muscles.find(m => m.id === id)).filter(Boolean);
    const groupNames = [...new Set(muscles.map(m => referenceData.groups.find(g => g.id === m.muscleGroupId)?.name).filter(Boolean))];
    return groupNames.join(', ') || (muscles.map(m => m.name).join(', ') || '—');
}
function equipmentFor(item) {
    const names = (item.equipmentIds ?? []).map(id => referenceData.equipment.find(e => e.id === id)?.name).filter(Boolean);
    return names.join(', ') || (item.isBodyweight ? 'Собственный вес' : 'Без оборудования');
}
function difficultyFor(value) {
    const s = String(value ?? '').toLowerCase();
    if (/лег|easy|beginner|low|началь/.test(s)) return ['Лёгкий','easy'];
    if (/слож|hard|advanced|high|высок/.test(s)) return ['Сложный','hard'];
    if (/сред|medium|intermediate|moderate/.test(s)) return ['Средний','medium'];
    return [value || '—','medium'];
}
function makeEdit(item, key, spec) {
    const button = el('button', undefined, 'admin-edit');
    button.type = 'button'; button.append(svg('edit'), el('span', 'Редактировать'));
    button.addEventListener('click', () => run(() => key === 'anatomy' ? openMapping(item) : open(spec,key,item.id), button));
    return button;
}
function makeActions(item,key,spec) {
    const wrap = el('div',undefined,'admin-actions');
    wrap.append(makeEdit(item,key,spec));
    if (key === 'users' || key === 'anatomy') return wrap;
    const holder=el('div',undefined,'admin-menu-holder'), more=el('button','⋮','admin-ellipsis');
    more.type='button'; more.setAttribute('aria-label','Дополнительные действия');
    const popup=el('div',undefined,'admin-more-popup'); popup.hidden=true;
    more.addEventListener('click', e => {e.stopPropagation(); document.querySelectorAll('.admin-more-popup').forEach(node=>{if(node!==popup)node.hidden=true;});popup.hidden=!popup.hidden;});
    const openBtn=el('button','Открыть');openBtn.type='button';openBtn.addEventListener('click',()=>run(()=>open(spec,key,item.id),openBtn));popup.append(openBtn);
    if (key === 'exercises') {
        const del=el('button','Удалить','danger');del.type='button';
        del.addEventListener('click',()=>{
            popup.hidden=true;
            if(!confirm(`Удалить упражнение «${item.name}»? Это действие нельзя отменить.`))return;
            run(async()=>{await api(`${spec.path}/${item.id}`,'DELETE');hideEditor();await load(1);return 'Упражнение удалено.';},del);
        });
        popup.append(del);
    }
    holder.append(more,popup);wrap.append(holder);return wrap;
}
function renderTable(key, spec) {
    const root=$('results'); root.replaceChildren();
    const total=cachedRows.length;
    const serverPage = key==='users'||key==='recipes';
    const rows=serverPage ? cachedRows : cachedRows.slice((page-1)*listPageSize,page*listPageSize);
    $('admin-empty').hidden=Boolean(rows.length);
    for(const item of rows) {
        const tr=el('tr');
        if(key==='exercises') {
            const name=el('td');const nameBox=el('div',undefined,'admin-name-cell');
            const img=document.createElement('img');img.className='admin-thumb';img.loading='lazy';img.src=pictureFor(item.name);img.alt='';
            nameBox.append(img,el('span',item.name,'admin-name'));name.append(nameBox);
            const muscle=el('td');const muscleBox=el('div',undefined,'admin-metadata');muscleBox.append(svg('muscle','admin-muscle-icon'),el('span',groupFor(item)));muscle.append(muscleBox);
            const equipment=el('td');const eqBox=el('div',undefined,'admin-metadata');eqBox.append(svg('dumbbell','admin-equipment-icon'),el('span',equipmentFor(item)));equipment.append(eqBox);
            const difficulty=el('td');const level=el('div',undefined,'admin-level'),[label,kind]=difficultyFor(item.difficultyLevel);
            level.append(el('span','▂▅▇','admin-bars '+(kind==='easy'?'easy':'')),el('span',label,'admin-difficulty '+(kind==='easy'?'easy':kind==='hard'?'hard':'')));difficulty.append(level);
            const actions=el('td');actions.append(makeActions(item,key,spec));tr.append(name,muscle,equipment,difficulty,actions);
        } else {
            const name=el('td');const nameBox=el('div',undefined,'admin-name-cell');
            nameBox.append(el('span', key==='users'?item.login:key==='anatomy'?item.nameRu:item.name,'admin-name'));name.append(nameBox);
            const info=el('td');info.textContent=key==='users'?item.email??'—':key==='anatomy'?item.objectName:item.description??'—';
            const extra=el('td');extra.textContent=key==='users'?(item.roles??[]).join(', '):key==='anatomy'?(item.muscleId?'Связана':'Нет связи'):item.location??item.category??'—';
            const status=el('td');status.textContent=key==='users'?(item.locked?'Заблокирован':'Активен'):'—';
            const actions=el('td');
            if(key==='users'){
                if(!(item.roles??[]).includes('Admin'))actions.append(action(item.locked?'Разблокировать':'Заблокировать',async()=>{await api(`${spec.path}/${encodeURIComponent(item.id)}/access`,'PUT',{locked:!item.locked});await load(page);return 'Доступ обновлён.';}));
            }else actions.append(makeActions(item,key,spec));
            tr.append(name,info,extra,status,actions);
        }
        root.append(tr);
    }
    const totalCount=key==='users' ? window.__adminUserTotal ?? total : total;
    const size=key==='users'?50:key==='recipes'?30:listPageSize;
    const first=totalCount ? (page-1)*size+1 : 0;
    $('admin-page-summary').textContent=`Показано ${first}–${Math.min((page-1)*size+rows.length,totalCount)} из ${totalCount}`;
    const count=key==='recipes' ? Math.max(page, page+(rows.length===30?1:0)) : Math.max(1,Math.ceil(totalCount/size));
    const nav=$('admin-pagination');nav.replaceChildren();
    function pageButton(label,target,selected=false,arrow=false){
        const button=el('button',label,(selected?'is-current ':'')+(arrow?'admin-page-arrow':''));
        button.type='button';button.disabled=target<1||target>count||target===page;
        if(selected)button.setAttribute('aria-current','page');
        button.addEventListener('click',()=>{if(key==='users'||key==='recipes')run(()=>load(target),button);else{page=target;renderTable(key,spec);}});
        nav.append(button);
    }
    pageButton('❮',page-1,false,true);
    const numbers=new Set([1,count,page,page-1,page+1,2,3,4,5]);
    let last=0;
    for(const n of [...numbers].filter(n=>n>=1&&n<=count).sort((a,b)=>a-b)){
        if(n>last+1)nav.append(el('span','…'));
        pageButton(String(n),n,n===page);last=n;
    }
    pageButton('❯',page+1,false,true);
}
async function load(pageNumber) {
    const version=++revision;
    const key=current(),spec=catalogs[key];
    const query=new URLSearchParams();
    const search=$('search').value.trim();
    if(search&&['users','products','recipes','exercises'].includes(key))query.set('search',search);
    if(key==='users')query.set('skip',(pageNumber-1)*50);
    if(key==='recipes')query.set('page',pageNumber);
    if(key==='products'&&$('category').value)query.set('category',$('category').value);
    if(key==='exercises'){
        if($('equipment-filter').value)query.set('equipmentId',$('equipment-filter').value);
        if($('difficulty-filter').value)query.set('difficultyLevel',$('difficulty-filter').value);
    }
    const result=await api(spec.path+'?'+query);
    if(version!==revision)return;
    page=pageNumber;
    let rows=key==='users'?result.items:result;
    if(key==='users')window.__adminUserTotal=result.total;
    if(search&&['muscles','groups','equipment','anatomy'].includes(key)){
        const term=search.toLocaleLowerCase('ru');
        rows=rows.filter(item=>(key==='anatomy'?`${item.nameRu} ${item.objectName} ${item.nameLatin}`:item.name).toLocaleLowerCase('ru').includes(term));
    }
    cachedRows=rows;
    if(key==='exercises')cachedRows.sort((a,b)=>sortMode==='name'?a.name.localeCompare(b.name,'ru'):a.id-b.id);
    $('new').hidden=!spec.fields;
    $('new').querySelector('span').textContent=key==='exercises'?'Добавить упражнение':'Добавить запись';
    renderTable(key,spec);
}

async function openMapping(item) {
    const version = ++editorRevision;
    const muscles = await api('/api/muscles');
    if (version !== editorRevision) return;
    $('editor-title').textContent = item.nameRu;
    additional.replaceChildren(el('p', item.description));
    const choice = field('muscleId', 'Проверенное соответствие в справочнике', 'select',
        true, 'muscles', item.muscleId, { muscles });
    choice.querySelector('option').textContent = 'Без связи';
    editor.replaceChildren(el('p', `${item.objectName} · ${item.nameLatin}`), choice, el('button', 'Сохранить связь'));
    editor.onsubmit = event => {
        event.preventDefault();
        run(async () => {
            await api('/api/muscle-model/mappings/' + encodeURIComponent(item.objectName), 'PUT', {
                muscleId: read(editor.elements.muscleId, 'select')
            });
            await load(1);
            return 'Связь сохранена.';
        }, event.submitter);
    };
    $('editor-panel').hidden = false;
}

async function showPlanningReview(id, parent) {
    const path = `/api/recepts/${id}/planning-review`;
    let review = {};
    try { review = await api(path); }
    catch (error) { if (error.status !== 404) throw error; }
    const form = el('form', undefined, 'training-form');
    const mealTypes = el('fieldset');
    mealTypes.append(el('legend', 'Приёмы пищи'));
    for (const [value, label] of [['breakfast','Завтрак'], ['lunch','Обед'], ['dinner','Ужин'], ['snack','Перекус']]) {
        const row = field('mealType', label, 'checkbox', false, null, review.mealTypes?.includes(value));
        row.querySelector('input').value = value;
        mealTypes.append(row);
    }
    form.append(mealTypes, field('cookedYieldGrams', 'Выход блюда, г', 'number', false, null, review.cookedYieldGrams),
        field('evidence', 'Источник данных и описание проверки', 'textarea', false, null, review.evidence));
    form.elements.evidence.maxLength = 2000;
    const tags = [
        ['presentAllergens', 'Присутствующие аллергены'],
        ['verifiedAbsentAllergens', 'Аллергены, отсутствие которых подтверждено'],
        ['verifiedRestrictions', 'Проверенные ограничения']
    ];
    for (const [name, label] of tags)
        form.append(field(name, label + ', через запятую', 'text', true, null, (review[name] ?? []).join(', ')));
    form.append(el('button', 'Сохранить проверку для планирования'));
    form.onsubmit = event => {
        event.preventDefault();
        run(async () => {
            const body = {
                mealTypes: [...form.querySelectorAll('[name=mealType]:checked')].map(input => input.value),
                cookedYieldGrams: read(form.elements.cookedYieldGrams, 'number'),
                evidence: form.elements.evidence.value
            };
            for (const [name] of tags) body[name] = form.elements[name].value.split(',').map(value => value.trim()).filter(Boolean);
            await api(path, 'PUT', body);
            return 'Проверка рецепта сохранена.';
        }, event.submitter);
    };
    parent.replaceChildren(form);
}

function ingredientRow(ingredient = {}) {
    const row = el('fieldset');
    row.append(el('legend', 'Ингредиент'), field('originalName', 'Название', 'text', false, null, ingredient.originalName),
        field('quantity', 'Количество', 'number', true, null, ingredient.quantity),
        field('quantityMax', 'Верхняя граница', 'number', true, null, ingredient.quantityMax),
        field('unit', 'Единица', 'text', true, null, ingredient.unit),
        field('productFoodId', 'Продукт по ID', 'int', true, null, ingredient.productFoodId));
    const productSearch = field('lookup', 'Найти продукт по названию', 'search', true);
    const result = el('select');
    result.setAttribute('aria-label', 'Подходящие продукты');
    result.addEventListener('change', () => {
        if (result.value) row.querySelector('[name=productFoodId]').value = result.value;
    });
    row.append(productSearch, action('Найти продукт', async () => {
        const term = productSearch.querySelector('input').value.trim();
        if (!term) throw new Error('Введите название продукта.');
        const items = await api('/api/product-foods?search=' + encodeURIComponent(term));
        result.replaceChildren(option('', items.length ? 'Выберите продукт' : 'Продукты не найдены'),
            ...items.map(item => option(item.id, item.name)));
    }), result, action('Убрать ингредиент', () => row.remove()));
    return row;
}

async function open(spec, key, id) {
    const version = ++editorRevision;
    const choices = {};
    const refs = [...new Set(spec.fields.map(item => item[4]).filter(Boolean))];
    const [item] = await Promise.all([
        id ? api(`${spec.path}/${id}`) : Promise.resolve({ status: 'active' }),
        ...refs.map(async ref => { choices[ref] = await api(catalogs[ref].path); })
    ]);
    if (version !== editorRevision) return;
    $('editor-title').textContent = id ? item.name : 'Новая запись';
    editor.replaceChildren();
    additional.replaceChildren();
    for (const [name, title, type, optional, source] of spec.fields) {
        editor.append(field(name, title, type, optional, source, item[name] ?? (macroFields.some(row => row[0] === name) ? 0 : undefined), choices));
    }
    const ingredients = el('div', undefined, 'training-stack');
    if (key === 'recipes') {
        ingredients.append(...(item.ingredients ?? []).map(ingredientRow));
        editor.append(el('h3', 'Ингредиенты'), ingredients, action('Добавить ингредиент', () => ingredients.append(ingredientRow())));
    }
    editor.append(el('button', 'Сохранить'));
    editor.onsubmit = event => {
        event.preventDefault();
        run(async () => {
            const body = Object.fromEntries(spec.fields.map(([name,,type]) => [name, read(editor.elements[name], type)]));
            if (key === 'recipes') {
                body.ingredients = [...ingredients.children].map(row => Object.fromEntries(
                    ['originalName','quantity','quantityMax','unit','productFoodId'].map(name => {
                        const input = row.querySelector(`[name=${name}]`);
                        return [name, read(input, input.type === 'number' ? 'number' : 'text') || null];
                    })));
            }
            const saved = await api(id ? `${spec.path}/${id}` : spec.path, id ? 'PUT' : 'POST', body);
            if (key === 'products') await loadCategories();
            await load(page);
            if (version === editorRevision) await open(spec, key, id ?? saved.id);
            return 'Запись сохранена.';
        }, event.submitter);
    };
    if (key === 'recipes' && id) additional.append(action('Проверить КБЖУ по ингредиентам', async () => {
        const nutrition = await api(`${spec.path}/${id}/nutrition`);
        const output = el('div');
        output.id = 'nutrition-report';
        const format = value => value ? `${value.calories} ккал · Б ${value.proteins} г · Ж ${value.fats} г · У ${value.carbohydrates} г` : '—';
        output.append(el('p', `Учтено ингредиентов: ${nutrition.calculatedIngredients} из ${nutrition.totalIngredients}`),
            el('p', `Расчёт по известным ингредиентам: ${format(nutrition.calculatedTotal)}`),
            el('p', `На порцию: ${format(nutrition.calculatedPerServing)}`));
        for (const ingredient of nutrition.missingIngredients) output.append(el('p', `${ingredient.name}: ${ingredient.reason}`, 'muted'));
        additional.querySelector('#nutrition-report')?.remove();
        additional.append(output);
    }));
    if (key === 'recipes' && id) {
        const review = el('div');
        additional.append(action('Разметить для планирования питания', () => showPlanningReview(id, review)), review);
    }
    if (id && ['muscles','groups','equipment'].includes(key)) {
        const param = { muscles: 'muscleId', groups: 'muscleGroupId', equipment: 'equipmentId' }[key];
        additional.append(action('Связанные упражнения', async () => {
            const related = await api(`/api/exercises?${param}=${id}`);
            const details = el('ul');
            for (const ex of related) {
                const row = el('li');
                row.append(link(ex.name, `/html/exercises.html?id=${ex.id}`));
                details.append(row);
            }
            if (!related.length) details.append(el('li', 'Связанных упражнений нет.'));
            additional.querySelector('ul')?.remove();
            additional.append(details);
        }));
    }
    $('editor-panel').hidden = false;
}

async function loadCategories() {
    categories = await api('/api/product-foods/categories');
    const currentCategory = $('category').value;
    $('category').replaceChildren(option('', 'Все категории'), ...categories.map(item => option(item, item)));
    if (categories.includes(currentCategory)) $('category').value = currentCategory;
}
for(const [key,spec] of Object.entries(catalogs)){
    $('section').append(option(key,spec.label));
    const button=el('button',undefined,'admin-section');button.type='button';button.dataset.section=key;
    button.append(svg(sectionIcons[key]),el('span',spec.label));
    button.addEventListener('click',()=>{ $('section').value=key;$('section').dispatchEvent(new Event('change')); });
    $('admin-sections').append(button);
}
$('admin-editor-close').addEventListener('click',hideEditor);
$('editor-panel').addEventListener('click',event=>{if(event.target===$('editor-panel'))hideEditor();});
window.addEventListener('keydown',e=>{if(e.key==='Escape'){hideEditor();}});
$('equipment-filter').addEventListener('change',()=>run(()=>load(1)));
$('difficulty-filter').addEventListener('change',()=>run(()=>load(1)));
$('page-size').addEventListener('change',()=>{listPageSize=Number($('page-size').value);page=1;renderTable(current(),catalogs[current()]);});
let searchTimer;
$('search').addEventListener('input',()=>{clearTimeout(searchTimer);searchTimer=setTimeout(()=>run(()=>load(1)),300);});
async function loadExerciseReferences(){
    const [muscles,groups,equipment]=await Promise.all([api('/api/muscles'),api('/api/muscle-groups'),api('/api/equipments')]);
    referenceData={muscles,groups,equipment};
    const select=$('equipment-filter');select.replaceChildren(option('','Оборудование: Все'),...equipment.map(item=>option(item.id,item.name)));
    const levels=['Лёгкий','Средний','Сложный','beginner','intermediate','advanced'];
    $('difficulty-filter').replaceChildren(option('','Сложность: Все'),...levels.map(level=>option(level,level)));
}
$('section').addEventListener('change',()=>{
    hideEditor();$('search').value='';$('equipment-filter').value='';$('difficulty-filter').value='';
    const key=current();const title=catalogs[key].label;
    $('admin-heading-title').textContent=title;
    $('admin-heading-subtitle').textContent=key==='exercises'?'Управление справочником упражнений.':'Управление разделом «'+title+'».';
    const labels=key==='exercises'?['Название','Мышечная группа','Оборудование','Сложность','Действие']:['Название','Описание / E-mail','Дополнительно','Статус','Действие'];
    $('admin-table-head').querySelectorAll('th').forEach((th,i)=>th.textContent=labels[i]);
    $('search').placeholder=key==='exercises'?'Найти упражнение...':'Поиск по разделу...';
    $('equipment-field').hidden=key!=='exercises';$('difficulty-field').hidden=key!=='exercises';
    $('category-field').hidden=key!=='products';
    document.querySelectorAll('.admin-section').forEach(button=>button.classList.toggle('is-active',button.dataset.section===key));
    run(async()=>{if(key==='products')await loadCategories();await load(1);});
});
$('search-form').addEventListener('submit',e=>{e.preventDefault();run(()=>load(1),e.submitter);});
$('category').addEventListener('change',()=>run(()=>load(1)));
$('new').addEventListener('click',e=>run(()=>open(catalogs[current()],current()),e.currentTarget));
$('previous').addEventListener('click',e=>run(()=>load(page-1),e.currentTarget));
$('next').addEventListener('click',e=>run(()=>load(page+1),e.currentTarget));
await run(async()=>{
    try{await loadExerciseReferences();}catch(e){notice('Справочники фильтров недоступны: '+e.message);}
    $('section').value='exercises';
    document.querySelector('[data-section="exercises"]').classList.add('is-active');
    await load(1);
});
