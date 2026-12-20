let region;
let message;
let dismissTimer;

export function notifyAction(text, error = false) {
    if (!text) return;
    if (!region) {
        region = document.createElement('div');
        region.className = 'fitgy-action-notice';
        region.setAttribute('popover', 'manual');
        region.hidden = true;
        message = document.createElement('p');
        message.setAttribute('aria-live', 'polite');
        message.setAttribute('aria-atomic', 'true');
        const close = document.createElement('button');
        close.type = 'button';
        close.textContent = '×';
        close.setAttribute('aria-label', 'Закрыть сообщение');
        close.onclick = dismiss;
        region.append(message, close);
        document.body.append(region);
    }

    clearTimeout(dismissTimer);
    region.dataset.error = String(error);
    region.hidden = false;
    region.showPopover?.();
    message.textContent = text;
    if (!error) dismissTimer = setTimeout(dismiss, 6000);
}

function dismiss() {
    clearTimeout(dismissTimer);
    region.hidePopover?.();
    region.hidden = true;
    message.textContent = '';
}
