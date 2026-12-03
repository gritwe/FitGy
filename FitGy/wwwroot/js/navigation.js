import { getCurrentAccount, api, el, link } from './fitgy-api.js';

const sections = [
    ['Главная', '/', 'M3 10l9-7 9 7v10h-6v-7H9v7H3z', true],
    ['Тренировки', '/html/training.html', 'M2 9v6m3-9v12m3-7h8m0-5v12m3-9v6m3-6v6M5 9h3m8 0h3M5 15h3m8 0h3', true],
    ['Питание', '/html/index.html', 'M4 3v7a3 3 0 0 0 6 0V3M7 3v18M17 21V3c-5 3-5 11 0 11h3', true],
    ['Прогресс', '/html/progress.html', 'M3 3v18h18M7 16v-4m5 4V8m5 8V5', true],
    ['Упражнения', '/html/exercises.html', 'M12 6c-3-2-6-2-10-1v15c4-1 7-1 10 1 3-2 6-2 10-1V5c-4-1-7-1-10 1zm0 0v15'],
    ['3D-модель тела', '/html/body.html', 'm12 2 9 5v10l-9 5-9-5V7zm0 10 9-5m-9 5L3 7m9 5v10']
];
const paths = {
    person: 'M16 8a4 4 0 1 1-8 0 4 4 0 0 1 8 0ZM4 21v-1a8 6 0 0 1 16 0v1',
    admin: 'M12 2l8 4v6c0 5-4 8-8 10-4-2-8-5-8-10V6zM9 12l2 2 4-4',
    signOut: 'M10 17l5-5-5-5m5 5H3m11-8h5a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-5',
    chevron: 'm6 9 6 6 6-6',
    more: 'M5 12h.01M12 12h.01M19 12h.01'
};
const current = ({
    '/index.html': '/',
    '/html/workout.html': '/html/training.html',
    '/html/workout-edit.html': '/html/training.html'
})[location.pathname] ?? location.pathname;
const shell = document.getElementById('fitgy-navigation');
const nav = el('nav', undefined, 'fitgy-sections');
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

function sectionLink(label, href, path) {
    const item = link('', href);
    item.append(icon(path), el('span', label));
    if (href === current) item.setAttribute('aria-current', 'page');
    return item;
}

function disclosure(trigger, panel, container) {
    trigger.setAttribute('aria-expanded', 'false');
    trigger.setAttribute('aria-controls', panel.id);
    panel.hidden = true;

    function setOpen(open) {
        panel.hidden = !open;
        trigger.setAttribute('aria-expanded', String(open));
    }
    trigger.addEventListener('click', () => setOpen(panel.hidden));
    document.addEventListener('click', event => {
        if (!panel.hidden && !container.contains(event.target)) setOpen(false);
    });
    document.addEventListener('keydown', event => {
        if (event.key === 'Escape' && !panel.hidden) {
            setOpen(false);
            trigger.focus();
        }
    });
}

const logo = link('', '/');
logo.className = 'fitgy-logo';
logo.setAttribute('aria-label', 'FitGy, главная');
const logoImage = el('img');
logoImage.src = '/img/logo/logo.png';
logoImage.alt = '';
logoImage.width = 536;
logoImage.height = 134;
logo.append(logoImage);

const primary = el('div', undefined, 'fitgy-nav-primary');
const extra = el('div', undefined, 'fitgy-nav-extra');
for (const [label, href, path, isPrimary] of sections) {
    (isPrimary ? primary : extra).append(sectionLink(label, href, path));
}

const more = el('button', undefined, 'fitgy-menu-toggle');
more.type = 'button';
if (extra.querySelector('[aria-current]')) more.classList.add('is-current');
more.append(icon(paths.more), el('span', 'Ещё'));
const morePanel = el('div', undefined, 'fitgy-more-panel');
morePanel.id = 'fitgy-more-panel';
morePanel.append(...[...extra.children].map(item => item.cloneNode(true)));
nav.append(primary, extra, more, morePanel);
shell.append(logo, nav);
disclosure(more, morePanel, shell);

const account = document.querySelector('[data-fitgy-account]');
const signIn = link('Войти', '/html/login.html');
signIn.className = 'fitgy-account-control';
const guestIcon = el('span', undefined, 'fitgy-account-icon');
guestIcon.append(icon(paths.person));
signIn.prepend(guestIcon);
account.append(signIn);

function showAccount(me) {
    if (me.isAdmin) extra.append(sectionLink('Администрирование', '/html/admin.html', paths.admin));

    const greeting = document.getElementById('greeting-name');
    if (greeting && me.login) greeting.textContent = me.login.trim().split(/\s+/)[0];

    const button = el('button', undefined, 'fitgy-account-control');
    button.type = 'button';
    button.setAttribute('aria-label', me.login ? `Меню профиля, ${me.login}` : 'Меню профиля');
    const avatar = el('span', undefined, 'fitgy-account-icon');
    avatar.append(icon(paths.person));
    button.append(avatar, el('span', me.login || 'Профиль', 'fitgy-account-name'), icon(paths.chevron));

    const panel = el('div', undefined, 'fitgy-account-panel');
    panel.id = 'fitgy-account-panel';
    panel.append(sectionLink('Профиль', '/html/profile.html', paths.person));
    if (me.isAdmin) panel.append(sectionLink('Администрирование', '/html/admin.html', paths.admin));

    const logout = el('button');
    logout.type = 'button';
    logout.append(icon(paths.signOut), el('span', 'Выйти'));
    const status = el('p', undefined, 'fitgy-nav-status');
    status.setAttribute('role', 'status');
    status.hidden = true;
    logout.addEventListener('click', async () => {
        logout.disabled = true;
        status.hidden = true;
        try {
            await api('/api/auth/logout', 'POST');
            location.assign('/html/login.html');
        } catch (error) {
            status.textContent = error.message;
            status.hidden = false;
            logout.disabled = false;
        }
    });
    panel.append(logout, status);
    account.replaceChildren(button, panel);
    disclosure(button, panel, account);
}

getCurrentAccount().then(showAccount).catch(() => {
    // When the account is unavailable, the sign-in link remains usable.
});
