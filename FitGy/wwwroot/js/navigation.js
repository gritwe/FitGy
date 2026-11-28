import { api, el, link } from './fitgy-api.js';

const sections = [
    ['Главная', '/', 'M3 10l9-7 9 7v10h-6v-7H9v7H3z', true],
    ['Тренировки', '/html/training.html', 'M2 9v6m3-9v12m3-7h8m0-5v12m3-9v6m3-6v6M5 9h3m8 0h3M5 15h3m8 0h3', true],
    ['Питание', '/html/index.html', 'M4 3v7a3 3 0 0 0 6 0V3M7 3v18M17 21V3c-5 3-5 11 0 11h3', true],
    ['Прогресс', '/html/progress.html', 'M3 3v18h18M7 16v-4m5 4V8m5 8V5', true],
    ['Справочники', '/html/exercises.html', 'M12 6c-3-2-6-2-10-1v15c4-1 7-1 10 1 3-2 6-2 10-1V5c-4-1-7-1-10 1zm0 0v15'],
    ['3D-модель тела', '/html/body.html', 'm12 2 9 5v10l-9 5-9-5V7zm0 10 9-5m-9 5L3 7m9 5v10'],
    ['Профиль', '/html/profile.html', 'M16 8a4 4 0 1 1-8 0 4 4 0 0 1 8 0ZM4 21v-1a8 6 0 0 1 16 0v1', true]
];
const current = ({
    '/index.html': '/',
    '/html/workout.html': '/html/training.html',
    '/html/workout-edit.html': '/html/training.html'
})[location.pathname] ?? location.pathname;
const shell = document.getElementById('fitgy-navigation');
const logo = link('Fit', '/');
logo.className = 'fitgy-logo';
logo.append(el('span', 'Gy'));
const nav = el('nav');
nav.id = 'fitgy-sections';
nav.setAttribute('aria-label', 'Основная навигация');

function icon(path) {
    const ns = 'http://www.w3.org/2000/svg';
    const svg = document.createElementNS(ns, 'svg');
    const shape = document.createElementNS(ns, 'path');
    svg.setAttribute('viewBox', '0 0 24 24');
    svg.setAttribute('aria-hidden', 'true');
    shape.setAttribute('d', path);
    svg.append(shape);
    return svg;
}
function addSection(label, href, path, primary) {
    const item = link('', href);
    item.append(icon(path), el('span', label));
    if (primary) item.className = 'fitgy-nav-primary';
    if (href === current) item.setAttribute('aria-current', 'page');
    nav.append(item);
    return item;
}

sections.filter(section => section[3]).forEach(section => addSection(...section));
const toggle = el('button');
toggle.append(icon('M4 6h16M4 12h16M4 18h16'), el('span', 'Ещё'));
toggle.type = 'button';
toggle.className = 'fitgy-menu-toggle';
toggle.setAttribute('aria-expanded', 'false');
nav.append(toggle);
for (const section of sections.filter(section => !section[3])) {
    const item = addSection(...section);
    item.id = 'fitgy-nav-' + item.pathname.split('/').pop().replace('.html', '');
}
toggle.setAttribute('aria-controls', 'fitgy-nav-exercises fitgy-nav-body fitgy-nav-account');

function setOpen(open) {
    shell.classList.toggle('is-open', open);
    toggle.setAttribute('aria-expanded', String(open));
}
toggle.onclick = () => setOpen(toggle.getAttribute('aria-expanded') !== 'true');
document.addEventListener('click', event => {
    if (!shell.contains(event.target)) setOpen(false);
});
document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && toggle.getAttribute('aria-expanded') === 'true') {
        setOpen(false);
        toggle.focus();
    }
});

const account = el('div', undefined, 'fitgy-account');
account.id = 'fitgy-nav-account';
const signIn = link('Войти', '/html/login.html');
account.append(signIn);
nav.append(account);
shell.append(logo, nav);
try {
    const me = await api('/api/auth/me');
    if (me.isAdmin) {
        const admin = addSection('Администрирование', '/html/admin.html', 'M12 2l8 4v6c0 5-4 8-8 10-4-2-8-5-8-10V6zM9 12l2 2 4-4');
        admin.id = 'fitgy-nav-admin';
        toggle.setAttribute('aria-controls', toggle.getAttribute('aria-controls') + ' fitgy-nav-admin');
        nav.append(account);
    }
    signIn.remove();
    const logout = el('button', 'Выйти');
    const status = el('span', undefined, 'fitgy-nav-status');
    logout.type = 'button';
    status.setAttribute('role', 'status');
    logout.onclick = async () => {
        logout.disabled = true;
        try {
            await api('/api/auth/logout', 'POST');
            location.assign('/html/login.html');
        } catch (error) {
            status.textContent = error.message;
            logout.disabled = false;
        }
    };
    account.append(logout, status);
} catch (error) {
    if (error.status !== 401) account.append(el('span', error.message, 'fitgy-nav-status'));
}
