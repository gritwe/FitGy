import { api, clearCsrf, el, localDate } from './fitgy-api.js';

const $ = selector => document.querySelector(selector);
const shell = $('.auth-shell');
const notice = $('#message');
const views = [...document.querySelectorAll('[data-view]')];
const register = $('#register');
const reset = $('#reset-password');
const mobile = matchMedia('(max-width: 680px)');
const query = new URLSearchParams(location.search);
const action = location.pathname.split('/').pop();
const isEmailLink = ['confirm-email', 'change-email'].includes(action);
const isAccountLink = isEmailLink || action === 'reset-password';
const credentials = { email: query.get('email'), token: query.get('token') };
let pendingEmailChange = false;
let currentView;

if (query.has('token') || query.has('email')) {
    query.delete('token');
    query.delete('email');
    history.replaceState(null, '', location.pathname + (query.size ? '?' + query : '') + location.hash);
}

const scenes = {
    login: ['Питание и тренировки под твою цель', 'Персональный план питания', 'Тренировки под твой уровень', 'Отслеживание прогресса'],
    register: ['Создай свой персональный план', 'Сбалансированное питание', 'Тренировки под твой уровень', 'Измеримый результат'],
    recovery: ['Верни доступ к своему аккаунту', 'Восстановление по электронной почте']
};

function clearError() {
    notice.hidden = true;
    document.querySelectorAll('[aria-invalid="true"]').forEach(field => field.removeAttribute('aria-invalid'));
}

function show(view, scene, focus = true) {
    clearError();
    currentView = view;
    const selected = views.find(section => section.dataset.view === view);
    for (const section of views) section.hidden = section !== selected;
    if (shell.dataset.scene !== scene) {
        const [title, ...items] = scenes[scene];
        shell.dataset.scene = scene;
        $('#auth-hero-title').textContent = title;
        $('#auth-hero-list').replaceChildren(...items.map(item => el('li', item)));
    }
    const heading = selected.querySelector('h1');
    document.title = heading.textContent + ' — FitGy';
    if (focus) heading.focus();
}

function success(title, description, label, href, icon = '✓') {
    $('#success-icon').textContent = icon;
    $('#success-title').textContent = title;
    $('#success-description').textContent = description;
    const link = $('#success-action');
    link.textContent = label;
    link.href = href;
    show('success', shell.dataset.scene);
}
function showError(message, field) {
    notice.textContent = message;
    notice.hidden = false;
    field?.setAttribute('aria-invalid', 'true');
}

function submit(form, run, errorMessage = error => error.message) {
    form.addEventListener('submit', async event => {
        event.preventDefault();
        const button = form.querySelector('[type="submit"]');
        if (button.disabled) return;
        clearError();
        const originalText = button.textContent;
        button.disabled = true;
        button.textContent = button.dataset.busy;
        const submittedView = currentView;
        try {
            await run(Object.fromEntries(new FormData(form)));
        } catch (error) {
            if (currentView === submittedView) showError(errorMessage(error));
        } finally {
            button.disabled = false;
            button.textContent = originalText;
        }
    });
}

const passwordRules = [
    ['Не менее 8 символов', value => value.length >= 8],
    ['Строчная и заглавная латинские буквы', value => /[a-z]/.test(value) && /[A-Z]/.test(value)],
    ['Хотя бы одна цифра', value => /[0-9]/.test(value)],
    ['Хотя бы один специальный символ', value => /[^a-zA-Z0-9]/.test(value)]
];
function setUpPassword(form, ruleList) {
    const field = form.elements.password;
    const confirmation = form.elements.confirmation;
    const items = passwordRules.map(([label]) => el('li', label));
    ruleList.replaceChildren(...items);
    function update() {
        const value = field.value;
        const results = passwordRules.map(([, validate]) => validate(value));
        items.forEach((item, index) => { item.dataset.met = results[index]; });
        field.setCustomValidity(value && !results.every(Boolean) ? 'Пароль должен соответствовать всем требованиям.' : '');
        confirmation?.setCustomValidity(confirmation.value && value !== confirmation.value ? 'Пароли не совпадают.' : '');
    }
    field.addEventListener('input', update);
    confirmation?.addEventListener('input', update);
    form.addEventListener('reset', () => queueMicrotask(update));
    update();
}
setUpPassword(register, $('#register-rules'));
setUpPassword(reset, $('#reset-rules'));

document.querySelectorAll('.auth-eye').forEach(button => {
    button.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2 12s4-6 10-6 10 6 10 6-4 6-10 6-10-6-10-6Z"/><circle cx="12" cy="12" r="2.7"/><path class="eye-slash" d="M4 4l16 16" hidden/></svg>';
    const field = button.previousElementSibling;
    function toggle(visible) {
        field.type = visible ? 'text' : 'password';
        button.setAttribute('aria-pressed', String(visible));
        button.setAttribute('aria-label', visible ? 'Скрыть пароль' : 'Показать пароль');
        button.querySelector('.eye-slash').toggleAttribute('hidden', !visible);
    }
    button.onclick = () => toggle(field.type === 'password');
    field.form.addEventListener('reset', () => toggle(false));
});

const login = $('#login');
login.addEventListener('input', clearError);
login.addEventListener('submit', async event => {
    event.preventDefault();
    const button = login.querySelector('[type="submit"]');
    if (button.disabled) return;
    clearError();
    button.disabled = true;
    button.textContent = button.dataset.busy;
    try {
        const data = Object.fromEntries(new FormData(login));
        await api('/api/auth/login', 'POST', { ...data, login: data.login.trim() });
        clearCsrf();
        login.reset();
        if (pendingEmailChange) {
            pendingEmailChange = false;
            show('verify', 'recovery');
        } else {
            const destination = redirectAfterLogin();
            success('Вы вошли!', 'Сейчас вы будете перенаправлены в приложение.', 'Перейти в приложение', destination);
            setTimeout(() => { if (currentView === 'success') location.assign(destination); }, 550);
        }
    } catch (error) {
        showError(error.status === 401 ? 'Неверный логин или пароль.' : error.message, login.elements.password);
    } finally {
        button.disabled = false;
        button.textContent = 'Войти';
    }
});

function redirectAfterLogin() {
    const returnUrl = query.get('ReturnUrl') ?? query.get('returnUrl');
    if (!returnUrl) return '/';
    try {
        const url = new URL(returnUrl, location.origin);
        if (url.origin === location.origin && !/^\/(?:account\/|html\/login\.html)/i.test(url.pathname)) return url.href;
    } catch { /* Некорректный адрес возврата. */ }
    return '/';
}

const firstStep = [...register.querySelectorAll('[data-register-step="1"] input')];
const secondStep = [...register.querySelectorAll('[data-register-step="2"] :is(input, select)')];
register.elements.birthDate.max = localDate();
function selectStep(step, focus = false) {
    register.dataset.step = step;
    for (const field of secondStep) field.disabled = mobile.matches && step === '1';
    if (focus) (step === '1' ? firstStep : secondStep)[0].focus();
}
$('#register-next').onclick = () => {
    if (firstStep.every(field => field.reportValidity())) selectStep('2', true);
};
$('#register-back').onclick = () => selectStep('1', true);
mobile.addEventListener('change', () => selectStep(register.dataset.step));
register.addEventListener('submit', event => {
    if (mobile.matches && register.dataset.step === '1') {
        event.preventDefault();
        event.stopImmediatePropagation();
        $('#register-next').click();
    }
});
submit(register, async data => {
    const login = data.login.trim();
    await api('/api/auth/register', 'POST', { ...data, fullName: data.fullName.trim(), login });
    register.reset();
    selectStep('1');
    $('#login').elements.login.value = login;
    success('Аккаунт создан!', 'Добро пожаловать в FitGy! Теперь можно войти и настроить свой план.', 'Войти в аккаунт', '#login');
});
submit($('#forgot-password'), async ({ email }) => {
    await api('/api/auth/forgot-password', 'POST', { email: email.trim() });
    success('Запрос принят', 'Если восстановление доступно для этого адреса, мы отправим ссылку. Проверьте входящие и папку «Спам».', 'Вернуться ко входу', '#login', '✉');
});
submit(reset, async ({ password }) => {
    await api('/api/auth/reset-password', 'POST', { ...credentials, password });
    reset.reset();
    success('Пароль изменён', 'Теперь можно войти в аккаунт с новым паролем.', 'Войти в аккаунт', '#login');
});
submit($('#verify'), async () => {
    try {
        await api('/api/auth/' + action, 'POST', credentials);
    } catch (error) {
        if (action !== 'change-email' || error.status !== 401) throw error;
        pendingEmailChange = true;
        $('#account-state').textContent = 'Войдите, чтобы подтвердить смену электронной почты.';
        show('login', 'login');
        return;
    }
    success(action === 'change-email' ? 'Почта изменена' : 'Почта подтверждена',
        'Настройки электронной почты обновлены.', 'Перейти в профиль', '/html/profile.html');
});

function route(focus = true) {
    const hash = location.hash.slice(1);
    if (hash === 'register') {
        show('register', 'register', focus);
        return;
    }
    if (hash === 'forgot-password') {
        show('forgot-password', 'recovery', focus);
        return;
    }
    if (!hash && isAccountLink) {
        if (!credentials.email || !credentials.token) {
            if (isEmailLink) {
                $('#invalid-action').href = '/html/profile.html#email';
                $('#invalid-action').textContent = 'Перейти в настройки почты';
            }
            show('invalid', 'recovery', focus);
        } else if (isEmailLink) {
            $('#verify-title').textContent = action === 'change-email' ? 'Смена электронной почты' : 'Подтверждение почты';
            $('#verify-description').textContent = 'Подтвердите адрес ' + credentials.email + '.';
            show('verify', 'recovery', focus);
        } else {
            show('reset-password', 'recovery', focus);
        }
        return;
    }
    show('login', 'login', focus);
}
selectStep('1');
route(false);
addEventListener('hashchange', () => route());
