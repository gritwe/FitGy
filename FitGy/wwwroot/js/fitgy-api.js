let csrf;
let currentAccount;

export function getCurrentAccount() {
    currentAccount ??= api('/api/auth/me');
    return currentAccount;
}

export function clearCsrf() {
    csrf = undefined;
}
export async function api(path, method = 'GET', body, signal) {
    const headers = { Accept: 'application/json' };
    if (method !== 'GET') {
        csrf ??= (await api('/api/auth/csrf-token')).csrfToken;
        headers['X-CSRF-TOKEN'] = csrf;
    }
    if (body !== undefined) headers['Content-Type'] = 'application/json';
    const response = await fetch(path, {
        method, headers, credentials: 'same-origin', signal,
        body: body === undefined ? undefined : JSON.stringify(body)
    });
    const raw = await response.text();
    let data = raw;
    try { data = raw ? JSON.parse(raw) : null; } catch { /* Допустим текстовый ответ. */ }
    if (!response.ok) {
        const message = ({
            401: 'Войдите в аккаунт.',
            403: 'Недостаточно прав.',
            404: 'Запись не найдена.'
        })[response.status];
        const errors = Object.values(data?.errors ?? {}).flat().join(' ');
        const detail = Array.isArray(data) ? data.join(' ') :
            typeof data === 'string' ? data : data?.error || data?.message || data?.title;
        const error = new Error(message ?? (errors || detail || `HTTP ${response.status}`));
        error.status = response.status;
        error.payload = data;
        throw error;
    }
    return data;
}

export function el(tag, value, className) {
    const node = document.createElement(tag);
    if (value !== undefined) node.textContent = value;
    if (className) node.className = className;
    return node;
}

export function link(label, href) {
    const anchor = el('a', label);
    anchor.href = href;
    return anchor;
}

export function option(value, label) {
    const node = el('option', label);
    node.value = value;
    return node;
}

export function localDate(date = new Date()) {
    return [date.getFullYear(), date.getMonth() + 1, date.getDate()]
        .map((part, index) => String(part).padStart(index ? 2 : 4, '0')).join('-');
}

export function displayDate(date) {
    return date.split('-').reverse().join('.');
}

export const workoutStates = {
    Planned: 'Запланирована', InProgress: 'Выполняется',
    Completed: 'Завершена', Skipped: 'Пропущена'
};
