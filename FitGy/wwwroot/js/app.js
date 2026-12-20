import { notifyAction } from './action-notice.js';
import { api, getCurrentAccount } from './fitgy-api.js';

const $ = selector => document.querySelector(selector);
const state = {
    preferred: new Map(),
    excluded: new Map(),
    profile: null
};
const mealNames = { breakfast: 'Завтрак', lunch: 'Обед', dinner: 'Ужин', snack: 'Перекус' };
const fmt = value => Number(value).toLocaleString('ru-RU', { maximumFractionDigits: 2 });
const esc = text => String(text ?? '').replace(/[&<>"']/g, char =>
    ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[char]);
function message(text, error = false) {
    notifyAction(text, error);
    const box = $('dialog[open] .dialog-message') ?? $('#message');
    box.textContent = text;
    box.classList.toggle('error', error);
    box.hidden = false;
    if (box.classList.contains('profile-message')) box.focus();
}
async function run(action, control) {
    if (control) control.disabled = true;
    document.querySelectorAll('#message, .dialog-message').forEach(box => { box.hidden = true; });
    try { await action(); } catch (error) { message(error.message, true); }
    finally { if (control) control.disabled = false; }
}
function form(id, action) {
    $(id).addEventListener('submit', event => {
        event.preventDefault();
        const target = event.currentTarget;
        const submitter = event.submitter;
        if (target.closest('#profile-workspace')) {
            const controls = [...$('#profile-workspace').querySelectorAll('button[type="submit"]')];
            if (controls.some(control => control.disabled)) return;
            for (const control of controls) control.disabled = true;
            run(() => action(Object.fromEntries(new FormData(target)), target, submitter))
                .finally(() => { for (const control of controls) control.disabled = false; });
            return;
        }
        run(() => action(Object.fromEntries(new FormData(target)), target),
            target.querySelector('button[type="submit"], button:not([type])'));
    });
}
function button(label, action, secondary = true) {
    const element = document.createElement('button');
    element.type = 'button';
    element.textContent = label;
    element.className = secondary ? 'secondary' : 'primary';
    element.onclick = () => run(action, element);
    return element;
}
function macro(value) {
    return value ? `${fmt(value.calories)} ккал · ${macroGrams(value)}` :
        'КБЖУ не определено';
}
function macroGrams(value) {
    return `Б ${fmt(value.proteins)} г · Ж ${fmt(value.fats)} г · У ${fmt(value.carbohydrates)} г`;
}
function showDialog(content) {
    const body = $('#dialog-body');
    body.replaceChildren();
    if (typeof content === 'string') body.innerHTML = content;
    else body.append(content);
    const dialog = $('#dialog');
    const status = dialog.querySelector('.dialog-message');
    if (status) status.hidden = true;
    if (!dialog.open) dialog.showModal();
}
$('#dialog-close')?.addEventListener('click', () => $('#dialog').close());
function productPicker(container, add) {
    container.innerHTML = `
        <input type="search"
               placeholder="Введите название продукта"
               autocomplete="off"
               aria-label="Название продукта">
        <div class="product-results" hidden></div>`;

    const input = container.querySelector('input');
    const results = container.querySelector('.product-results');

    let timer;
    let version = 0;

    function close() {
        clearTimeout(timer);
        version++;
        results.replaceChildren();
        results.hidden = true;
    }

    input.oninput = () => {
        close();

        const term = input.value.trim();
        if (term.length < 2) return;

        const current = version;

        timer = setTimeout(async () => {
            try {
                const products = await api(
                    '/api/product-foods/suggestions?search='
                    + encodeURIComponent(term)
                );

                if (current !== version) return;

                results.hidden = false;

                for (const product of products) {
                    results.append(button(product.name, () => {
                        add(product);
                        input.value = '';
                        close();
                    }));
                }

                if (!products.length)
                    results.textContent = 'Продукты не найдены.';

            } catch (error) {
                if (current !== version) return;
                results.hidden = false;
                results.textContent = error.message;
            }
        }, 300);
    };

    input.onkeydown = event => {
        if (event.key === 'Enter')
            event.preventDefault();

        if (event.key === 'Escape')
            close();
    };

    container.onfocusout = event => {
        if (!container.contains(event.relatedTarget))
            close();
    };
}

async function initProfile() {
    const workspace = $('#profile-workspace');
    const mobile = matchMedia('(max-width: 680px)');
    const personal = $('#personal');
    const body = $('#profile');
    const settings = $('#settings');
    const sections = new Map([
        ['#personal-data', $('#personal-panel')],
        ['#nutrition-settings', $('#nutrition-settings-panel')],
        ['#preferences', $('#preferences-panel')],
        ['#email', $('#email-panel')]
    ]);
    const personalDate = new Date();
    personal.elements.birthDate.max = [
        personalDate.getFullYear(), personalDate.getMonth() + 1, personalDate.getDate()
    ].map(part => String(part).padStart(2, '0')).join('-');

    function renderSection(focus = false) {
        const hash = location.hash;
        const active = sections.has(hash) ? hash : mobile.matches ? '' : '#personal-data';
        workspace.toggleAttribute('data-overview', !active);
        $('#profile-overview').hidden = Boolean(active);
        for (const [key, section] of sections) section.hidden = key !== active;
        for (const link of document.querySelectorAll('.profile-nav a')) {
            if (link.hash === active) link.setAttribute('aria-current', 'location');
            else link.removeAttribute('aria-current');
        }
        if (focus) {
            $('#message').hidden = true;
            (sections.get(active)?.querySelector('h2') ?? $('#overview-title')).focus({ preventScroll: true });
            window.scrollTo(0, 0);
        }
    }
    window.addEventListener('hashchange', () => renderSection(true));
    mobile.addEventListener('change', () => renderSection());

    function fill(target, values) {
        for (const [name, value] of Object.entries(values)) {
            const field = target.elements.namedItem(name);
            if (!field || value == null) continue;
            if (field.tagName === 'SELECT' && !Array.from(field.options).some(option => option.value === String(value)))
                field.add(new Option(String(value), String(value)));
            field.value = value;
        }
    }
    function renderIdentity(data) {
        const name = data.fullName?.trim() || data.userName;
        $('#profile-name').textContent = name;
        $('#profile-initials').textContent = name.split(/\s+/).slice(0, 2).map(word => [...word][0]).join('').toUpperCase();
        $('#profile-identity-email').textContent = data.email;
        $('#profile-email').textContent = data.email + (data.emailConfirmed ? ' · Почта подтверждена' : ' · Ожидает подтверждения');
        $('#confirm-email-form').hidden = data.emailConfirmed;
    }
    function renderTarget(data) {
        const target = $('#nutrition-target');
        target.hidden = !data;
        $('#nutrition-empty').hidden = Boolean(data);
        $('#profile-target-summary').textContent = data ? macro({ ...data, calories: data.dailyCalories }) : 'Норма пока не рассчитана';
        const calculated = $('#nutrition-calculated-at');
        calculated.hidden = !data?.calculatedAtUtc;
        if (!data) return;
        for (const value of target.querySelectorAll('[data-macro]')) {
            const key = value.dataset.macro;
            value.textContent = fmt(data[key]) + (key === 'dailyCalories' ? ' ккал' : ' г');
        }
        if (data.calculatedAtUtc) {
            calculated.dateTime = data.calculatedAtUtc;
            calculated.textContent = 'Рассчитано ' + new Date(data.calculatedAtUtc).toLocaleDateString('ru-RU');
        }
    }
    try {
        state.profile = await api('/api/profile/me');
    } catch (error) {
        if (error.status !== 401) throw error;
        const signIn = $('#profile-sign-in');
        signIn.href = '/html/login.html?ReturnUrl=' + encodeURIComponent(location.pathname + location.hash);
        signIn.hidden = false;
        return;
    }
    const p = state.profile;
    fill(personal, { ...p, login: p.userName });
    fill(body, p);
    renderIdentity(p);
    renderTarget(p.nutrition);
    if (p.nutrition) {
        fill(settings, p.nutrition);

        for (const id of p.nutrition.preferredProductIds ?? [])
            state.preferred.set(id, 'Продукт № ' + id);

        for (const id of p.nutrition.excludedProductIds ?? [])
            state.excluded.set(id, 'Продукт № ' + id);
    }

    function renderProducts() {
        for (const type of ['preferred', 'excluded']) {
            const list = $('#' + type);

            const items = Array.from(state[type], ([id, name]) =>
                button(name + ' ×', () => {
                    state[type].delete(id);
                    renderProducts();
                })
            );

            list.replaceChildren(...items);

            if (!items.length)
                list.textContent = 'Список пуст.';
        }
    }

    productPicker($('#preferred-picker'), product => {
        state.excluded.delete(product.id);
        state.preferred.set(product.id, product.name);
        renderProducts();
    });

    productPicker($('#excluded-picker'), product => {
        state.preferred.delete(product.id);
        state.excluded.set(product.id, product.name);
        renderProducts();
    });

    renderProducts();

    for (const type of ['preferred', 'excluded']) {
        for (const id of state[type].keys()) {
            api('/api/product-foods/' + id).then(product => {
                if (state[type].has(id) && product?.name) {
                    state[type].set(id, product.name);
                    renderProducts();
                }
            }).catch(() => { });
        }
    }
    renderSection();
    workspace.hidden = false;

    async function saveBody(fields) {
        const payload = { height: +fields.height, weight: +fields.weight,
            trainingFrequency: +fields.trainingFrequency,
            fitnessLevel: state.profile.fitnessLevel ?? 'beginner',
            availableEquipment: state.profile.availableEquipment ?? '',
            trainingGoal: state.profile.trainingGoal
        };
        await api('/api/profile', state.profile.id ? 'PUT' : 'POST', payload);
        state.profile = await api('/api/profile/me');
    }
    form('#personal', async data => {
        const personalData = { ...data, fullName: data.fullName.trim(), login: data.login.trim() };
        await api('/api/profile/personal', 'PUT', personalData);
        csrf = null;
        Object.assign(state.profile, personalData, { userName: personalData.login });
        renderIdentity(state.profile);
        message('Личные данные сохранены.');
    });
    form('#profile', async data => {
        await saveBody(data);
        message('Параметры сохранены. Нажмите «Сохранить и пересчитать», чтобы обновить норму.');
    });
    form('#settings', async (data, _, submitter) => {
        const preferences = submitter?.closest('#preferences-panel');
        let bodySaved = false;
        if (!preferences) {
            if (!body.reportValidity()) return;
            const fields = Object.fromEntries(new FormData(body));
            if (!state.profile.id || Object.entries(fields).some(([key, value]) => +value !== +state.profile[key])) {
                await saveBody(fields);
                bodySaved = true;
            }
        } else if (!state.profile.id) {
            throw new Error('Сначала заполните параметры тела в разделе «Питание и цели».');
        }
        let result;
        try {
            result = await api('/api/nutrition-settings', 'PUT', {
                ...data,
                preferredProductIds: [...state.preferred.keys()],
                excludedProductIds: [...state.excluded.keys()]
            });
        } catch (error) {
            if (bodySaved) throw new Error('Параметры тела сохранены. Норма не пересчитана. ' + error.message);
            throw error;
        }
        renderTarget(result);
        message(preferences ? 'Предпочтения и норма КБЖУ сохранены.' : 'Данные сохранены. Норма КБЖУ пересчитана.');
    });
    form('#confirm-email-form', async () => {
        await api('/api/auth/request-email-confirmation', 'POST', { email: state.profile.email });
        message('Запрос принят. Проверьте входящие и папку «Спам».');
    });
    form('#change-email-form', async ({ email }, target) => {
        await api('/api/auth/request-email-change', 'POST', { email: email.trim() });
        target.reset();
        message('Запрос принят. Проверьте входящие на новом адресе.');
    });
}


const nutrition = {
    plans: [], plan: null, todayPlan: null, day: 0, today: '', settings: null,
    planRequest: 0, editRequests: new Map(), reportRequests: { shopping: 0, statistics: 0 }
};
const goalLabels = { maintenance: 'Поддержание веса', loss: 'Снижение веса', gain: 'Набор массы' };
const macroFields = [
    ['proteins', 'Белки', 'cyan'], ['fats', 'Жиры', 'purple'], ['carbohydrates', 'Углеводы', 'yellow']
];
const emptyNutrition = { calories: 0, proteins: 0, fats: 0, carbohydrates: 0 };
const localDate = () => {
    const now = new Date();
    return [now.getFullYear(), now.getMonth() + 1, now.getDate()].map(value => String(value).padStart(2, '0')).join('-');
};
const dateLabel = (date, options = { weekday: 'long', day: 'numeric', month: 'long' }) =>
    new Date(date + 'T12:00:00').toLocaleDateString('ru-RU', options);
const kcal = value => value == null ? '—' : fmt(value) + ' ккал';
const progress = (actual, target) => actual != null && target > 0 ? 100 * actual / target : null;
const barWidth = value => Math.max(0, Math.min(100, value ?? 0));
const planLabel = plan => {
    const status = plan.startDate > nutrition.today
        ? 'Запланированный'
        : plan.endDate < nutrition.today
            ? 'Завершённый'
            : 'Активный';

    return status + ' · ' +
        (goalLabels[plan.goal] ?? 'План питания') + ' · ' +
        dateLabel(plan.startDate, { dateStyle: 'short' }) + ' — ' +
        dateLabel(plan.endDate, { dateStyle: 'short' });
};

function consumed(day) {
    const meals = day?.meals.filter(meal => meal.consumptionStatus === 'eaten') ?? [];
    if (meals.some(meal => meal.nutrition == null)) return null;
    return meals.reduce((total, meal) => {
        for (const key of Object.keys(emptyNutrition)) total[key] += meal.nutrition[key];
        return total;
    }, { ...emptyNutrition });
}

function renderToday() {
    const plan = nutrition.todayPlan;
    const day = plan?.days.find(day => day.date === nutrition.today);
    const target = plan?.dailyTarget ?? nutrition.settings;
    const actual = consumed(day);
    const percentage = progress(actual?.calories, target?.calories);
    const remaining = actual == null || target?.calories == null ? null : target.calories - actual.calories;
    $('#today-date-label').textContent = dateLabel(nutrition.today);
    $('#today-percentage').textContent = percentage == null ? '—' : fmt(Math.round(percentage)) + '%';
    $('#today-ring').style.setProperty('--percent', barWidth(percentage) + '%');
    $('#today-calories-bar').style.width = barWidth(percentage) + '%';
    $('#today-consumed').textContent = actual == null || target?.calories == null ?
        kcal(actual?.calories) + (target ? ' / ' + kcal(target.calories) : '') :
        fmt(actual.calories) + ' из ' + kcal(target.calories);
    $('#today-remaining').textContent = actual == null ? 'У съеденных блюд есть позиции без КБЖУ.' :
        remaining == null ? 'Дневная норма ещё не настроена.' :
        (remaining < 0 ? 'Сверх нормы ' : 'Осталось ') + kcal(Math.abs(remaining));
    $('#today-macros').innerHTML = macroFields.map(([key, name, color]) =>
        '<div><span class="muted">' + name + '</span><strong>' +
        (actual ? fmt(actual[key]) + ' г' : '—') +
        (target ? ' / ' + fmt(target[key]) + ' г' : '') +
        '</strong><div class="bar" aria-hidden="true"><div class="bar-fill ' + color +
        '" style="width:' + barWidth(progress(actual?.[key], target?.[key])) + '%"></div></div></div>').join('');
    const empty = $('#today-empty');
    empty.hidden = Boolean(day);
    empty.innerHTML = '<h3>На сегодня нет приёмов пищи</h3>' + (nutrition.settings ?
        '<p class="muted">Создайте план, который включает сегодняшнюю дату.</p><button class="primary open-generate" type="button">Создать план</button>' :
        '<p class="muted">Заполните профиль и сохраните настройки, чтобы рассчитать норму и получить рацион.</p><a class="button primary" href="/html/profile.html#nutrition-settings">Настроить питание</a>');
    renderMeals($('#today-meals'), day, plan?.id);
}

function selectDay(index) {
    const days = nutrition.plan?.days ?? [];
    if (index < 0 || index >= days.length) return;
    nutrition.day = index;
    $('#days').value = String(index);
    renderPlan();
}

function renderPlan() {
    const plan = nutrition.plan;
    const day = plan?.days[nutrition.day];
    $('#plan-content').hidden = !plan;
    $('#plan-empty').hidden = Boolean(day);
    $('#plan-empty-title').textContent = plan ? 'В этом плане нет приёмов пищи' : 'У вас пока нет плана';
    $('#prev-day').disabled = !day || nutrition.day === 0;
    $('#next-day').disabled = !day || nutrition.day === plan.days.length - 1;
    $('#days').disabled = !day;
    if (!plan) return;
    $('#target-calories').textContent = kcal(plan.dailyTarget?.calories);
    $('#target-macros').textContent = plan.dailyTarget ? macroGrams(plan.dailyTarget) : 'КБЖУ не определено';
    $('#total-calories').textContent = kcal(day?.nutrition?.calories);
    $('#daily-total').textContent = day?.nutrition ? macroGrams(day.nutrition) : 'КБЖУ не определено';
    const warning = $('#target');
    warning.hidden = !day || !(plan.balanceWarnings ?? []).length;
    warning.textContent = (plan.balanceWarnings ?? []).join(' ');
    renderMeals($('#meals'), day, plan.id);
}

function reportSelection(selector, id) {
    const select = $(selector);
    select.replaceChildren(...nutrition.plans.map(plan => new Option(planLabel(plan), plan.id)));
    select.disabled = !nutrition.plans.length;
    if (id && nutrition.plans.some(plan => plan.id === +id)) select.value = String(id);
    return Number(select.value);
}

async function loadPlans(selectedId) {
    nutrition.plans = (await api('/api/meal-plans')).slice().sort((a, b) =>
        b.startDate.localeCompare(a.startDate) || b.id - a.id);
    const currentPlans = nutrition.plans
        .filter(plan => plan.userId && plan.startDate <= nutrition.today && nutrition.today <= plan.endDate)
        .sort((a, b) => b.id - a.id);
    const address = new URL(location.href);
    const requested = selectedId ?? Number(address.searchParams.get('planId'));
    const upcoming = nutrition.plans
        .filter(plan => plan.startDate > nutrition.today)
        .sort((a, b) => a.startDate.localeCompare(b.startDate))[0];

    const preferred =
        nutrition.plans.find(plan => plan.id === requested)?.id
        ?? currentPlans[0]?.id
        ?? upcoming?.id
        ?? nutrition.plans[0]?.id;
    const selected = reportSelection('#plans', preferred);
    reportSelection('#shopping-plan-select', selected);
    reportSelection('#statistics-plan-select', selected);
    const selectedPlan = selected ? api('/api/meal-plans/' + selected + '/days') : Promise.resolve(null);
    const plan = await selectedPlan;
    nutrition.todayPlan = null;
    for (const current of currentPlans) {
        const candidate = current.id === selected ? plan : await api('/api/meal-plans/' + current.id + '/days');
        if (candidate.days.some(day => day.date === nutrition.today)) {
            nutrition.todayPlan = candidate;
            break;
        }
    }
    renderToday();
    setPlan(plan);
}

function setPlan(plan) {
    nutrition.plan = plan;
    const address = new URL(location.href);
    if (plan) address.searchParams.set('planId', String(plan.id));
    else address.searchParams.delete('planId');
    history.replaceState(null, '', address);
    const days = plan?.days ?? [];
    nutrition.day = Math.max(0, days.findIndex(day => day.date === nutrition.today));
    $('#days').replaceChildren(...days.map((day, index) => new Option(dateLabel(day.date), index)));
    $('#days').value = String(nutrition.day);
    renderPlan();
}

async function choosePlan(id) {
    const request = ++nutrition.planRequest;
    try {
        const plan = await api('/api/meal-plans/' + id + '/days');
        if (request === nutrition.planRequest) setPlan(plan);
    } catch (error) {
        if (request !== nutrition.planRequest) return;
        if (nutrition.plan) $('#plans').value = String(nutrition.plan.id);
        throw error;
    }
}

async function editPlan(planId, path, method, body) {
    await api('/api/nutrition/' + path, method, body);
    $('#dialog').close();
    notifyAction('Изменения в приёме пищи сохранены.');
    const version = (nutrition.editRequests.get(planId) ?? 0) + 1;
    nutrition.editRequests.set(planId, version);
    const plan = await api('/api/meal-plans/' + planId + '/days');
    if (nutrition.editRequests.get(planId) !== version) return;
    if (nutrition.plan?.id === planId) {
        nutrition.plan = plan;
        renderPlan();
    }
    if (nutrition.todayPlan?.id === planId) {
        nutrition.todayPlan = plan;
        renderToday();
    }
}

function renderMeals(container, day, planId) {
    container.replaceChildren();
    for (const meal of day?.meals ?? []) {
        const card = document.createElement('article');
        card.className = 'surface meal-tile';
        card.dataset.mealId = meal.id;
        const title = mealNames[meal.mealType] ?? meal.mealType;
        const status = meal.consumptionStatus;
        card.innerHTML = '<header class="meal-tile-head"><div><h3>' + esc(title) + '</h3><span class="muted">' +
            esc(meal.time?.slice(0, 5)) + '</span></div><span class="meal-status ' + esc(status) + '">' +
            esc({ eaten: 'Съедено', skipped: 'Пропущено', planned: 'Без отметки' }[status]) +
            '</span></header><p class="meal-macro muted">' + macro(meal.nutrition) + '</p>';
        const update = (path, method, body) => editPlan(planId, path, method, body);
        const dishes = document.createElement('div');
        dishes.className = 'meal-dishes';
        if (!meal.dishes.length) dishes.innerHTML = '<p class="muted">В приёме пищи пока нет блюд.</p>';
        for (const item of meal.dishes) dishes.append(renderDish(item, meal, update));
        const add = button('Добавить блюдо', () => recipeDialog(meal, null, update));
        add.classList.add('add-dish');
        const marks = document.createElement('div');
        marks.className = 'meal-marks';
        function mark(label, value, secondary) {
            return button(label, () => update('meals/' + meal.id + '/status', 'PUT', { status: value }), secondary);
        }
        if (status !== 'eaten' && meal.dishes.length) marks.append(mark('Съел', 'eaten', false));
        if (status !== 'skipped') marks.append(mark('Пропустил', 'skipped', true));
        if (status !== 'planned') marks.append(mark('Снять отметку', 'planned', true));
        card.append(dishes);
        if (status === 'planned') card.append(add);
        card.append(marks);
        container.append(card);
    }
}

function renderDish(item, meal, update) {
    const dish = document.createElement('div');
    dish.className = 'dish-row';
    const name = button(item.name ?? 'Блюдо', () => viewRecipe(item));
    name.className = 'dish-name';
    const meta = document.createElement('div');
    meta.className = 'dish-meta muted';
    meta.textContent = [item.grams == null ? '' : fmt(item.grams) + ' г',
        item.portions == null ? '' : fmt(item.portions) + ' порц.', macro(item.nutrition)].filter(Boolean).join(' · ');
    const copy = document.createElement('div');
    copy.append(name, meta);
    dish.append(copy);
    if (meal.consumptionStatus !== 'planned') return dish;
    const menu = document.createElement('details');
    menu.className = 'dish-menu';
    menu.innerHTML = '<summary aria-label="Действия с блюдом">⋯</summary>';
    const actions = document.createElement('div');
    actions.className = 'dish-options';
    const path = 'items/' + item.id;
    actions.append(button('Заменить', () => recipeDialog(meal, item, update)),
        button('Подобрать замену по КБЖУ', () => update(path + '/replace', 'POST', {})),
        button(item.recipeId ? 'Изменить порции' : 'Изменить вес', () => quantityDialog(item, update)));
    if (item.recipeId) actions.append(button('Изменить состав', () => ingredientDialog(item, update)));
    const remove = button('Удалить блюдо', () => {
        showDialog('<h2>Удалить блюдо?</h2><p>' + esc(item.name) + '</p><button class="danger" id="delete-dish">Удалить</button>');
        $('#delete-dish').onclick = event => run(() => update(path, 'DELETE'), event.currentTarget);
    });
    remove.classList.add('danger');
    actions.append(remove);
    menu.append(actions);
    menu.addEventListener('click', event => { if (event.target.closest('button')) menu.open = false; });
    dish.append(menu);
    return dish;
}

function quantityDialog(item, update) {
    const product = item.recipeId == null;
    const field = product ? 'grams' : 'portions';
    const label = product ? 'Вес, г' : 'Количество порций';

    showDialog('<h2>' + label + '</h2><form id="portion-form"><label>' + label +
        '<input name="' + field + '" type="number" step="' + (product ? '10' : '0.5') +
        '" min="' + (product ? '10' : '0.5') +
        '" max="' + (product ? '5000' : '10') +
        '" value="' + (product ? item.grams ?? 100 : item.portions ?? 1) +
        '" required></label><button class="primary">Сохранить</button></form>');

    form('#portion-form', data => update(
        'items/' + item.id + '/' + field,
        'PUT',
        { [field]: +data[field] }
    ));
}

function ingredientDialog(item, update) {
    const portions = item.portions || 1;
    const ingredients = new Map();
    for (const { productId, name, grams } of item.ingredients ?? []) {
        const previous = ingredients.get(productId)?.gramsPerPortion ?? 0;
        ingredients.set(productId, { productId, name, gramsPerPortion: previous + grams / portions });
    }
    showDialog('<h2>Состав одной порции</h2><form id="ingredient-form"><div id="ingredient-list"></div>' +
        '<button class="primary" type="submit">Сохранить состав</button></form><div id="ingredient-picker"></div>');
    function render() {
        const list = $('#ingredient-list');
        list.replaceChildren();
        for (const ingredient of ingredients.values()) {
            const row = document.createElement('div');
            row.className = 'ingredient-row';
            const label = document.createElement('label');
            label.textContent = ingredient.name + ', г';
            const grams = document.createElement('input');
            Object.assign(grams, {
                type: 'number',
                required: true,
                min: '0',
                max: '5000',
                step: 'any',
                value: ingredient.gramsPerPortion > 0 && ingredient.gramsPerPortion < 0.01
                    ? ingredient.gramsPerPortion.toPrecision(2)
                    : ingredient.gramsPerPortion.toLocaleString('en-US', { useGrouping: false, maximumFractionDigits: 2 })
            });
            grams.oninput = () => { ingredient.gramsPerPortion = grams.valueAsNumber; };
            label.append(grams);
            const remove = button('×', () => { ingredients.delete(ingredient.productId); render(); });
            remove.classList.add('icon-button');
            remove.setAttribute('aria-label', 'Удалить ' + ingredient.name);
            row.append(label, remove);
            list.append(row);
        }
    }
    render();
    productPicker($('#ingredient-picker'), product => {
        if (!ingredients.has(product.id)) ingredients.set(product.id, { productId: product.id, name: product.name, gramsPerPortion: 100 });
        render();
    });
    form('#ingredient-form', () => {
        if (!ingredients.size) throw new Error('Добавьте хотя бы один ингредиент.');
        if ([...ingredients.values()].some(({ gramsPerPortion }) =>
            !Number.isFinite(gramsPerPortion) || gramsPerPortion <= 0))
            throw new Error('Укажите для каждого ингредиента массу больше нуля.');
        return update('items/' + item.id + '/ingredients', 'PUT', {
            ingredients: [...ingredients.values()].map(({ productId, gramsPerPortion }) => ({ productId, gramsPerPortion }))
        });
    });
}

function viewRecipe(item) {
    const ingredients = item.ingredients ?? [];
    showDialog('<h2>' + esc(item.name) + '</h2><p class="muted">' + macro(item.nutrition) +
        (item.grams == null ? '' : ' · ' + fmt(item.grams) + ' г') + '</p><h3>Ингредиенты</h3>' +
        (ingredients.length ? '<ul class="recipe-ingredients">' + ingredients.map(ingredient => '<li><span>' +
            esc(ingredient.name) + '</span><strong>' + fmt(ingredient.grams) + ' г</strong></li>').join('') + '</ul>' :
            '<p class="muted">Состав не указан.</p>') + '<h3>Приготовление</h3><p class="recipe-method">' +
        esc(item.cookingMethod || 'Способ приготовления не указан.') + '</p>');
}

let candidatesRequest;
function getCandidates() {
    candidatesRequest ??= api('/api/meal-plans/recipe-candidates').catch(error => { candidatesRequest = null; throw error; });
    return candidatesRequest;
}

async function openCandidate(recipeId) {
    const recipe = await api('/api/meal-plans/recipe-candidates/' + recipeId);
    viewRecipe({
        ...recipe, grams: recipe.portionGrams, nutrition: recipe.nutritionPerPortion,
        ingredients: recipe.ingredients.map(ingredient => ({ ...ingredient, grams: ingredient.gramsPerPortion }))
    });
}

function showRecipeFilters(container, options, choose, mealType) {
    const types = Object.entries(mealNames).map(([value, name]) => '<option value="' + value + '">' + name + '</option>').join('');
    container.innerHTML = '<form class="recipe-filters"><label>Название<input type="search" name="name" placeholder="Например, творог"></label>' +
        (mealType ? '' : '<label>Приём пищи<select name="mealType"><option value="">Любой</option>' + types + '</select></label>') +
        '<fieldset><legend>КБЖУ на порцию</legend><label>Ккал, до<input type="number" name="calories" min="0" step="any"></label>' +
        '<label>Белки, г, от<input type="number" name="proteins" min="0" step="any"></label>' +
        '<label>Жиры, г, до<input type="number" name="fats" min="0" step="any"></label>' +
        '<label>Углеводы, г, до<input type="number" name="carbohydrates" min="0" step="any"></label></fieldset></form>' +
        '<p class="recipe-count muted" role="status"></p><div class="recipe-list"></div>';
    const filters = container.querySelector('form');
    const list = container.querySelector('.recipe-list');
    const count = container.querySelector('.recipe-count');
    let limit = 24;
    function render() {
        list.replaceChildren();
        const values = Object.fromEntries(new FormData(filters));
        const name = values.name.trim().toLowerCase().replaceAll('ё', 'е');
        const matches = options.filter(recipe => {
            const n = recipe.nutritionPerPortion;
            return recipe.name.toLowerCase().replaceAll('ё', 'е').includes(name) &&
                (!values.mealType || recipe.mealTypes.includes(values.mealType)) &&
                (values.calories === '' || n.calories <= +values.calories) &&
                (values.proteins === '' || n.proteins >= +values.proteins) &&
                (values.fats === '' || n.fats <= +values.fats) &&
                (values.carbohydrates === '' || n.carbohydrates <= +values.carbohydrates);
        });
        count.textContent = matches.length ? 'Найдено: ' + fmt(matches.length) : 'Рецепты по этим условиям не найдены.';
        for (const recipe of matches.slice(0, limit)) list.append(recipeRow(recipe, () => choose(recipe)));
        if (matches.length > limit) list.append(button('Показать ещё', () => { limit += 24; render(); }));
    }
    filters.addEventListener('submit', event => event.preventDefault());
    filters.addEventListener('input', () => { limit = 24; render(); });
    render();
}

function recipeRow(recipe, choose) {
    const row = document.createElement('article');
    row.className = 'recipe-row';
    row.innerHTML = '<div><h3>' + esc(recipe.name) + '</h3><p class="muted">' + macro(recipe.nutritionPerPortion) +
        ' · ' + fmt(recipe.portionGrams) + ' г</p>' + '</div>';
    row.append(button(choose.label ?? 'Открыть', choose));
    return row;
}

async function recipeDialog(meal, item, update) {
    const options = (await getCandidates()).filter(recipe => recipe.mealTypes.includes(meal.mealType));
    showDialog('<h2>' + (item ? 'Заменить блюдо' : 'Добавить блюдо') + '</h2><p class="muted">' +
        esc(mealNames[meal.mealType] ?? meal.mealType) + '</p><div id="recipe-picker"></div>' +
        '<form id="recipe-selection" hidden><h3 id="recipe-selected"></h3><label>Количество порций' +
        '<input name="portions" type="number" value="1" min="0.5" max="10" step="0.5" required></label>' +
        '<p id="recipe-preview" class="muted"></p><button class="primary" id="recipe-confirm" type="submit">' +
        (item ? 'Заменить' : 'Добавить в рацион') + '</button></form>');
    const selection = $('#recipe-selection');
    let chosen;
    function preview() {
        const portions = selection.elements.portions.valueAsNumber;
        $('#recipe-preview').textContent = Number.isFinite(portions) && portions > 0 ?
            macro(Object.fromEntries(Object.entries(chosen.nutritionPerPortion).map(([key, value]) => [key, value * portions]))) : '';
    }
    showRecipeFilters($('#recipe-picker'), options, recipe => {
        chosen = recipe;
        selection.hidden = false;
        $('#recipe-selected').textContent = recipe.name;
        preview();
        selection.elements.portions.focus();
    }, meal.mealType);
    selection.elements.portions.oninput = preview;
    form('#recipe-selection', data => update(item ? 'items/' + item.id + '/replace' : 'meals/' + meal.id + '/items',
        'POST', { recipeId: chosen.recipeId, portions: +data.portions }));
}

function renderShopping(shopping, id) {
    const products = shopping.products ?? [];
    const unresolved = shopping.unresolvedItemIds?.length;
    $('#download').hidden = !products.length || Boolean(unresolved);
    $('#download').href = '/api/nutrition/plans/' + id + '/shopping-list.csv';
    $('#shopping-warning').textContent = unresolved ?
        'У ' + unresolved + ' блюд отсутствует состав. Чтобы скачать полный список, замените эти блюда или укажите их состав.' :
        'Количество продуктов рассчитано по всем блюдам выбранного плана.';
    $('#shopping').innerHTML = products.length ?
        '<ul class="shopping-list">' + products.map(product => '<li><span>' +
            esc(product.name) + '</span><strong>' + fmt(product.grams) + ' г</strong></li>').join('') + '</ul>' :
        '<p class="muted">Для этого плана список покупок пуст.</p>';
}

function renderStatistics(stats, plan) {
    const totals = stats.eatenNutrition;
    const days = plan.days.map(day => ({ ...day, eaten: consumed(day) }));
    const target = plan.dailyTarget?.calories ?? 0;
    const markedDays = days.filter(day => day.meals.some(meal => meal.consumptionStatus === 'eaten')).length;
    const average = markedDays && totals ? totals.calories / markedDays : null;
    const largest = Math.max(1, target, ...days.map(day => day.eaten?.calories ?? 0));
    const history = days.flatMap(day => day.meals.filter(meal => meal.consumptionStatus !== 'planned')
        .map(meal => ({ date: day.date, meal }))).reverse();
    $('#stats').innerHTML = '<div class="stats-kpis">' +
        [['Приёмов пищи', stats.planned], ['Съедено', stats.eaten], ['Пропущено', stats.skipped], ['Без отметки', stats.unmarked]]
            .map(([label, count]) => '<div class="surface panel"><span class="muted">' + label + '</span><strong>' + fmt(count) + '</strong></div>').join('') +
        '</div><div class="surface panel"><h3>Подтверждённое потребление</h3><p>' + macro(totals) +
        '</p><p class="muted">Цель на день · ' + kcal(target) +
        (average == null ? '' : ' · Среднее по дням с отметкой «Съедено» · ' + kcal(average)) +
        '</p><ul class="shopping-list stats-days">' +
        days.map(day => '<li><span>' + dateLabel(day.date, { day: 'numeric', month: 'short' }) + '</span><div class="bar" aria-hidden="true"><div class="bar-fill green" style="width:' +
            barWidth(progress(day.eaten?.calories, largest)) + '%"></div></div><strong>' +
            kcal(day.eaten?.calories) + '</strong></li>').join('') + '</ul></div>' +
        '<div class="surface panel"><h3>История отметок</h3>' +
        (history.length ? '<ul class="shopping-list">' + history.map(({ date, meal }) => '<li><span>' +
            dateLabel(date, { day: 'numeric', month: 'short' }) + ' · ' + esc(mealNames[meal.mealType] ?? meal.mealType) +
            '</span><strong>' + (meal.consumptionStatus === 'eaten' ? 'Съедено' : 'Пропущено') + '</strong></li>').join('') +
            '</ul>' : '<p class="muted">В этом плане пока нет отметок.</p>') + '</div>';
}

async function loadReport(tab) {
    const reports = {
        shopping: { select: '#shopping-plan-select', output: '#shopping', endpoint: 'shopping-list' },
        statistics: { select: '#statistics-plan-select', output: '#stats', endpoint: 'statistics' }
    };
    const report = reports[tab];
    const request = ++nutrition.reportRequests[tab];
    const id = Number($(report.select).value);
    const output = $(report.output);
    if (tab === 'shopping') {
        $('#shopping-warning').textContent = '';
        $('#download').hidden = true;
    }
    output.textContent = id ? 'Загружаем данные…' : 'Создайте план питания, чтобы увидеть данные.';
    if (!id) return;
    try {
        const [result, plan] = await Promise.all([
            api('/api/nutrition/plans/' + id + '/' + report.endpoint),
            tab === 'statistics' ? api('/api/meal-plans/' + id + '/days') : null
        ]);
        if (request !== nutrition.reportRequests[tab]) return;
        if (tab === 'shopping') renderShopping(result, id);
        else renderStatistics(result, plan);
    } catch (error) {
        if (request !== nutrition.reportRequests[tab]) return;
        output.textContent = 'Не удалось загрузить данные.';
        throw error;
    }
}

function tabFromLocation() {
    const hash = location.hash.slice(1);
    return document.querySelector('[data-panel="' + CSS.escape(hash || 'myday') + '"]') ? hash || 'myday' : 'myday';
}

async function showTab() {
    const tab = tabFromLocation();
    document.querySelectorAll('[data-tab]').forEach(link => {
        if (link.dataset.tab === tab) link.setAttribute('aria-current', 'page');
        else link.removeAttribute('aria-current');
    });
    document.querySelectorAll('[data-panel]').forEach(panel => { panel.hidden = panel.dataset.panel !== tab; });
    if (tab === 'recipes') {
        const catalog = $('#recipe-catalog');
        if (!nutrition.settings) {
            catalog.innerHTML = '<p>Сначала сохраните <a href="/html/profile.html#nutrition-settings">настройки питания</a>.</p>';
        } else if (!catalog.querySelector('form')) {
            catalog.textContent = 'Загружаем рецепты…';
            try {
                showRecipeFilters(catalog, await getCandidates(), recipe => openCandidate(recipe.recipeId));
            } catch (error) {
                catalog.textContent = 'Не удалось загрузить рецепты.';
                throw error;
            }
        }
    }
    if (tab === 'shopping' || tab === 'statistics') await loadReport(tab);
}

async function initNutrition() {
    nutrition.today = localDate();
    try {
        await getCurrentAccount();
    } catch (error) {
        if (error.status !== 401) throw error;
        $('#nutrition-guest').hidden = false;
        return;
    }
    const settings = await api('/api/nutrition-settings').catch(error => {
        if (error.status === 404) return null;
        throw error;
    });
    nutrition.settings = settings && { ...settings, calories: settings.dailyCalories };
    const generateDialog = $('#generate-dialog');
    document.addEventListener('click', event => {
        if (!event.target.closest('.open-generate')) return;
        generateDialog.querySelector('.dialog-message').hidden = true;
        generateDialog.showModal();
    });
    $('.close-generate').onclick = () => generateDialog.close();
    $('#generate').elements.startDate.value = nutrition.today;
    $('#generate').elements.startDate.min = nutrition.today;
    form('#generate', async data => {
        const plan = await api('/api/meal-plans/generate', 'POST',
            { ...data, durationDays: +data.durationDays, mealsPerDay: +data.mealsPerDay }).catch(error => {
            const missingMeals = error.payload?.missingMealTypes?.map(type => mealNames[type] ?? type);
            if (missingMeals?.length) error.message += '\n' + missingMeals.join(', ');
            throw error;
        });
        generateDialog.close();
        message('План питания готов.');
        await loadPlans(plan.id);
        if (location.hash !== '#plan') location.hash = 'plan';
    });
    $('#plans').onchange = event => run(() => choosePlan(+event.target.value));
    $('#prev-day').onclick = () => selectDay(nutrition.day - 1);
    $('#next-day').onclick = () => selectDay(nutrition.day + 1);
    $('#days').onchange = event => selectDay(+event.target.value);
    for (const tab of ['shopping', 'statistics']) {
        $('#' + tab + '-plan-select').onchange = () => run(() => loadReport(tab));
    }
    await loadPlans();
    $('#nutrition-workspace').hidden = false;
    addEventListener('hashchange', () => run(showTab));
    await showTab();
}

await run(async () => {
    if (document.body.dataset.page === 'profile') await initProfile();
    else await initNutrition();
});
$('#nutrition-loading')?.setAttribute('hidden', '');

$('#profile-loading')?.setAttribute('hidden', '');
