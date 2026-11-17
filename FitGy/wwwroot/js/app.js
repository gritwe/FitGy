const $ = selector => document.querySelector(selector);
const state = { plan: null, day: 0, candidates: [], pantry: new Map(), excluded: new Map(), profile: null };
const mealNames = { breakfast: 'Завтрак', lunch: 'Обед', dinner: 'Ужин', snack: 'Перекус' };
const statuses = { planned: 'Без отметки', eaten: 'Съел', skipped: 'Пропустил' };
const fmt = value => Number(value).toLocaleString('ru-RU', { maximumFractionDigits: 2 });
const tags = text => text.split(',').map(value => value.trim()).filter(Boolean);
const esc = text => String(text ?? '').replace(/[&<>"']/g, char =>
    ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[char]);
let csrf;
function message(text, error = false) {
    const box = $('#message');
    box.textContent = text;
    box.classList.toggle('error', error);
    box.hidden = false;
}
async function api(path, method = 'GET', body) {
    const headers = {};
    if (method !== 'GET') {
        csrf ??= (await api('/api/auth/csrf-token')).csrfToken;
        headers['X-CSRF-TOKEN'] = csrf;
    }
    if (body !== undefined) headers['Content-Type'] = 'application/json';
    const response = await fetch(path, {
        method, headers, credentials: 'same-origin',
        body: body === undefined ? undefined : JSON.stringify(body)
    });
    const text = await response.text();
    let payload = text;
    if ((response.headers.get('content-type') ?? '').includes('json') && text) payload = JSON.parse(text);
    if (!response.ok) {
        const description = typeof payload === 'string' ? payload : Array.isArray(payload) ? payload.join('\n') : payload.message ??
            Object.values(payload.errors ?? {}).flat().join('\n');
        throw new Error(response.status === 401 && path !== '/api/auth/login' ? 'Войдите в аккаунт через раздел «Аккаунт».' :
            description || 'Не удалось выполнить запрос.');
    }
    return payload || null;
}
async function run(action, control) {
    if (control) control.disabled = true;
    $('#message').hidden = true;
    try { await action(); } catch (error) { message(error.message, true); }
    finally { if (control) control.disabled = false; }
}
function form(id, action) {
    $(id).addEventListener('submit', event => {
        event.preventDefault();
        run(() => action(Object.fromEntries(new FormData(event.currentTarget)), event.currentTarget),
            event.currentTarget.querySelector('button[type="submit"], button:not([type])'));
    });
}
function button(label, action, secondary = true) {
    const element = document.createElement('button');
    element.type = 'button';
    element.textContent = label;
    if (secondary) element.className = 'secondary';
    element.onclick = () => run(action, element);
    return element;
}
function macro(value) {
    return value ? `${fmt(value.calories)} ккал · Б ${fmt(value.proteins)} · Ж ${fmt(value.fats)} · У ${fmt(value.carbohydrates)} г` :
        'КБЖУ не определено';
}
function showDialog(content) {
    const body = $('#dialog-body');
    body.replaceChildren();
    if (typeof content === 'string') body.innerHTML = content;
    else body.append(content);
    $('#dialog').showModal();
}
$('#dialog-close').onclick = () => $('#dialog').close();
function productPicker(container, add) {
    container.innerHTML = '<label>Найти продукт<input type="search" placeholder="Введите название" aria-label="Название продукта"></label><button type="button" class="secondary">Найти</button><div class="product-results"></div>';
    const input = container.querySelector('input');
    const search = container.querySelector('button');
    const results = container.querySelector('.product-results');
    search.onclick = () => run(async () => {
        if (!input.value.trim()) throw new Error('Введите название продукта.');
        const products = await api('/api/product-foods?search=' + encodeURIComponent(input.value.trim()));
        results.replaceChildren();
        for (const product of products) results.append(button(product.name, () => add(product)));
        if (!products.length) results.textContent = 'Продукты не найдены.';
    }, search);
    input.onkeydown = event => { if (event.key === 'Enter') { event.preventDefault(); search.click(); } };
}
async function initAccount() {
    try {
        const me = await api('/api/auth/me');
        $('#account-state').textContent = 'Вы вошли как ' + me.login;
    } catch { $('#account-state').textContent = 'Войдите, чтобы сохранять планы питания.'; }
    form('#login', async data => {
        await api('/api/auth/login', 'POST', data);
        csrf = null;
        location.href = '/';
    });
    form('#register', async data => {
        await api('/api/auth/register', 'POST', data);
        message('Аккаунт создан. Теперь войдите по логину и паролю.');
    });
    form('#recovery', async data => {
        const { action, ...body } = data;
        await api('/api/auth/' + action, 'POST', body);
        message(action.startsWith('request-') || action === 'forgot-password' ?
            'Если операция доступна для адреса, письмо будет отправлено.' : 'Готово.');
    });
    const query = new URLSearchParams(location.search);
    if (query.has('token')) {
        const action = location.pathname.split('/').pop();
        const recovery = $('#recovery');
        recovery.elements.email.value = query.get('email') ?? '';
        recovery.elements.token.value = query.get('token') ?? '';
        if (['confirm-email', 'change-email', 'reset-password'].includes(action)) recovery.elements.action.value = action;
        history.replaceState(null, '', location.pathname);
    }
}
async function initProfile() {
    state.profile = await api('/api/profile/me');
    const p = state.profile;
    const fill = (selector, values) => {
        for (const [name, value] of Object.entries(values)) {
            const field = $(selector).elements.namedItem(name);
            if (field && value != null) {
                if (field.tagName === 'SELECT' && !Array.from(field.options).some(option => option.value === String(value)))
                    field.add(new Option(String(value), String(value)));
                field.value = value;
            }
        }
    };
    fill('#personal', { ...p, login: p.userName });
    fill('#profile', p);
    $('#profile-email').textContent = `${p.email} · ${p.emailConfirmed ? 'Почта подтверждена' : 'Ожидает подтверждения'}`;
    if (p.nutrition) {
        fill('#settings', { ...p.nutrition,
            preferences: p.nutrition.preferences.join(', '), allergens: p.nutrition.allergens.join(', '),
            restrictions: p.nutrition.restrictions.join(', ') });
        $('#nutrition-target').textContent = macro({ ...p.nutrition, calories: p.nutrition.dailyCalories });
        for (const id of p.nutrition.excludedProductIds) {
            const product = await api('/api/product-foods/' + id);
            state.excluded.set(id, product.name);
        }
    }
    function renderExcluded() {
        $('#excluded').replaceChildren(...Array.from(state.excluded, ([id, name]) =>
            button(name + ' ×', () => { state.excluded.delete(id); renderExcluded(); })));
    }
    productPicker($('#excluded-picker'), product => { state.excluded.set(product.id, product.name); renderExcluded(); });
    renderExcluded();
    form('#personal', async data => {
        await api('/api/profile/personal', 'PUT', data);
        csrf = null;
        message('Личные данные сохранены.');
    });
    form('#profile', async data => {
        const body = { ...data, height: +data.height, weight: +data.weight,
            trainingFrequency: +data.trainingFrequency, restrictions: p.restrictions ?? '', preferences: p.preferences ?? '' };
        await api('/api/profile', state.profile.id ? 'PUT' : 'POST', body);
        state.profile = await api('/api/profile/me');
        message('Параметры сохранены. Пересчитайте настройки питания, чтобы обновить норму.');
    });
    form('#settings', async data => {
        const result = await api('/api/nutrition-settings', 'PUT', {
            ...data, preferences: tags(data.preferences), allergens: tags(data.allergens),
            restrictions: tags(data.restrictions), excludedProductIds: [...state.excluded.keys()]
        });
        $('#nutrition-target').textContent = macro({ ...result, calories: result.dailyCalories });
        message('Настройки и норма КБЖУ сохранены.');
    });
}
async function loadPlans(selected) {
    const plans = await api('/api/meal-plans');
    const select = $('#plans');
    select.replaceChildren(new Option('Выберите план', ''));
    for (const plan of plans.slice().reverse())
        select.add(new Option(`${plan.startDate} — ${plan.endDate}`, plan.id));
    if (selected) { select.value = selected; await loadPlan(+selected); }
}
async function loadPlan(id) {
    if (!id) return;
    state.plan = await api(`/api/meal-plans/${id}/days`);
    state.candidates = await api('/api/meal-plans/recipe-candidates');
    const days = $('#days');
    days.replaceChildren(...state.plan.days.map((day, i) => new Option(`День ${day.dayNumber} · ${day.date}`, i)));
    state.day = Math.min(state.day, state.plan.days.length - 1);
    days.value = state.day;
    $('#plan-content').hidden = false;
    $('#target').textContent = 'Дневная цель · ' + macro(state.plan.dailyTarget);
    renderDay();
    const [shopping, statistics] = await Promise.all([
        api(`/api/nutrition/plans/${id}/shopping-list`),
        api(`/api/nutrition/plans/${id}/statistics`)
    ]);
    $('#stats').textContent = `Съедено ${statistics.eaten} · Пропущено ${statistics.skipped} · Без отметки ${statistics.unmarked}. Подтверждено · ${macro(statistics.eatenNutrition)}`;
    $('#shopping').innerHTML = '<table><thead><tr><th>Продукт</th><th>Количество</th></tr></thead><tbody>' +
        shopping.products.map(product => `<tr><td>${esc(product.name)}</td><td>${fmt(product.grams)} г</td></tr>`).join('') + '</tbody></table>';
    $('#shopping-warning').textContent = shopping.unresolvedItemIds.length ?
        'У некоторых старых блюд не определён состав. Замените их для полного списка.' : '';
    $('#download').href = `/api/nutrition/plans/${id}/shopping-list.csv`;
}
async function update(path, method, data) {
    await api(path, method, data);
    $('#dialog').close();
    await loadPlan(state.plan.id);
}
function recipeDialog(meal, item) {
    const options = state.candidates.filter(recipe => recipe.mealTypes.includes(meal.mealType));
    showDialog('<h2>' + (item ? 'Заменить блюдо' : 'Добавить блюдо') + '</h2><form id="recipe-choice"><label>Блюдо<select name="recipeId">' +
        options.map(recipe => `<option value="${recipe.recipeId}">${esc(recipe.name)} · ${fmt(recipe.nutritionPerPortion.calories)} ккал</option>`).join('') +
        '</select></label><label>Порций<input name="portions" type="number" min="0.01" max="100" step="0.01" value="1" required></label><button>Сохранить</button></form>');
    form('#recipe-choice', data => update(item ? `/api/nutrition/items/${item.id}/replace` :
        `/api/nutrition/meals/${meal.id}/items`, 'POST', { recipeId: +data.recipeId, portions: +data.portions }));
}
function ingredientDialog(item) {
    const portions = item.portions || 1;
    const ingredients = new Map((item.ingredients ?? []).map(i => [i.productId,
        { productId: i.productId, name: i.name, gramsPerPortion: i.grams / portions }]));
    showDialog('<h2>Состав одной порции</h2><p class="muted">Измените граммы, удалите строку или добавьте продукт.</p><div id="ingredient-list"></div><div id="ingredient-picker"></div><button id="save-ingredients" type="button">Сохранить состав</button>');
    function render() {
        const list = $('#ingredient-list');
        list.replaceChildren();
        for (const [id, ingredient] of ingredients) {
            const row = document.createElement('div');
            row.className = 'ingredient-row';
            const label = document.createElement('span');
            label.textContent = ingredient.name;
            const grams = document.createElement('input');
            Object.assign(grams, { type: 'number', min: '0.001', max: '100000', step: '0.001', value: ingredient.gramsPerPortion });
            grams.setAttribute('aria-label', ingredient.name + ', граммы на порцию');
            grams.oninput = () => { ingredient.gramsPerPortion = +grams.value; };
            row.append(label, grams, button('×', () => { ingredients.delete(id); render(); }));
            list.append(row);
        }
    }
    render();
    productPicker($('#ingredient-picker'), product => {
        if (!ingredients.has(product.id)) ingredients.set(product.id, { productId: product.id, name: product.name, gramsPerPortion: 100 });
        render();
    });
    $('#save-ingredients').onclick = event => run(() => update(`/api/nutrition/items/${item.id}/ingredients`, 'PUT',
        { ingredients: [...ingredients.values()].map(({ productId, gramsPerPortion }) => ({ productId, gramsPerPortion })) }), event.currentTarget);
}
function renderDay() {
    const day = state.plan.days[state.day];
    $('#day-title').textContent = `День ${day.dayNumber} · ${day.date}`;
    $('#daily-total').textContent = macro(day.nutrition);
    const meals = $('#meals');
    meals.replaceChildren();
    for (const meal of day.meals) {
        const card = document.createElement('section');
        card.className = 'card';
        card.innerHTML = `<div class="meal-header"><h2>${esc(mealNames[meal.mealType] ?? meal.mealType)}</h2><span class="meal-status">${esc(statuses[meal.consumptionStatus])}</span></div><p class="macro">${macro(meal.nutrition)}</p>`;
        if (meal.markedAtUtc) {
            const date = document.createElement('small');
            date.textContent = new Date(meal.markedAtUtc).toLocaleString('ru-RU');
            card.append(date);
        }
        const marks = document.createElement('div');
        marks.className = 'actions';
        for (const [status, label] of Object.entries(statuses))
            marks.append(button(label, () => update(`/api/nutrition/meals/${meal.id}/status`, 'PUT', { status })));
        card.append(marks);
        for (const item of meal.dishes) {
            const dish = document.createElement('div');
            dish.className = 'dish';
            dish.innerHTML = `<h3>${esc(item.name)}</h3><p class="macro">${macro(item.nutrition)}</p><small>${item.portions == null ? '' : fmt(item.portions) + ' порц. · '}${item.grams == null ? '' : fmt(item.grams) + ' г'}</small><details><summary>Рецепт и ингредиенты</summary><p>${esc(item.cookingMethod)}</p><ul>${(item.ingredients ?? []).map(i => `<li>${esc(i.name)} · ${fmt(i.grams)} г <button type="button" data-product="${i.productId}" class="secondary">Подробнее</button></li>`).join('')}</ul></details>`;
            for (const info of dish.querySelectorAll('[data-product]')) info.onclick = () => run(async () => {
                const product = await api('/api/product-foods/' + info.dataset.product);
                showDialog(`<h2>${esc(product.name)}</h2><p>${esc(product.category)}</p><p>На 100 г · ${macro(product)}</p>`);
            }, info);
            const actions = document.createElement('div');
            actions.className = 'actions';
            actions.append(button('Заменить', () => recipeDialog(meal, item)),
                button('Подобрать замену', () => update(`/api/nutrition/items/${item.id}/replace`, 'POST', {})),
                button('Состав', () => ingredientDialog(item)),
                button(item.portions == null ? 'Количество, г' : 'Порции', () => {
                    showDialog('<h2>Количество порций</h2><form id="portion-form"><label>Порций<input name="portions" type="number" min="0.01" max="100" step="0.01" value="' + (item.portions ?? item.grams ?? 1) + '" required></label><button>Сохранить</button></form>');
                    form('#portion-form', data => update(`/api/nutrition/items/${item.id}/portions`, 'PUT', { portions: +data.portions }));
                }),
                button('Удалить', () => update(`/api/nutrition/items/${item.id}`, 'DELETE')));
            dish.append(actions);
            card.append(dish);
        }
        card.append(button('Добавить блюдо', () => recipeDialog(meal)));
        meals.append(card);
    }
}
function renderPantry() {
    const container = $('#pantry-products');
    container.replaceChildren();
    for (const [id, product] of state.pantry) {
        const row = document.createElement('div');
        row.className = 'ingredient-row';
        const label = document.createElement('span');
        label.textContent = product.name;
        const input = document.createElement('input');
        Object.assign(input, { type: 'number', min: '0', max: '1000000', step: '0.1', placeholder: 'Граммы' });
        input.value = product.grams ?? '';
        input.setAttribute('aria-label', product.name + ', граммы');
        input.oninput = () => { product.grams = input.value === '' ? null : +input.value; };
        row.append(label, input, button('×', () => { state.pantry.delete(id); renderPantry(); }));
        container.append(row);
    }
}
async function initNutrition() {
    const today = new Date();
    $('#generate').elements.startDate.value = [today.getFullYear(), String(today.getMonth() + 1).padStart(2, '0'), String(today.getDate()).padStart(2, '0')].join('-');
    form('#generate', async data => {
        const plan = await api('/api/meal-plans/generate', 'POST',
            { ...data, durationDays: +data.durationDays, mealsPerDay: +data.mealsPerDay });
        state.day = 0;
        await loadPlans(plan.id);
    });
    $('#plans').onchange = event => run(() => { state.day = 0; return loadPlan(+event.target.value); });
    $('#days').onchange = event => { state.day = +event.target.value; renderDay(); };
    productPicker($('#pantry-picker'), product => { state.pantry.set(product.id, { name: product.name, grams: null }); renderPantry(); });
    form('#pantry-search', async data => {
        const matches = await api('/api/nutrition/pantry-search', 'POST', {
            products: [...state.pantry].map(([productId, value]) => ({ productId, grams: value.grams })),
            maxMissing: +data.maxMissing
        });
        $('#pantry-results').innerHTML = matches.length ? matches.map(match =>
            `<div class="dish"><h3>${esc(match.recipe.name)}</h3><p class="macro">${macro(match.recipe.nutritionPerPortion)} на порцию</p><p>${match.missingIngredients.length ? 'Не хватает · ' + match.missingIngredients.map(i => esc(i.name) + ' ' + fmt(i.gramsPerPortion) + ' г').join(', ') : 'Все ингредиенты есть'}</p></div>`).join('') :
            '<p>Подходящих проверенных рецептов нет. Проверьте продукты и ограничения.</p>';
    });
    await loadPlans();
}
$('#logout').onclick = event => run(async () => {
    await api('/api/auth/logout', 'POST', {});
    csrf = null;
    location.href = '/html/login.html';
}, event.currentTarget);
await run(async () => {
    try { await api('/api/auth/me'); $('#logout').hidden = false; } catch { /* Экран входа доступен без сессии. */ }
    if (document.body.dataset.page === 'account') await initAccount();
    else if (document.body.dataset.page === 'profile') await initProfile();
    else await initNutrition();
});
