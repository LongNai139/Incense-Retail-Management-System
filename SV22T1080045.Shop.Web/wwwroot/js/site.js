document.querySelectorAll('.fade-up').forEach((element) => {
    if (!('IntersectionObserver' in window)) {
        element.classList.add('visible');
        return;
    }

    const observer = new IntersectionObserver((entries, currentObserver) => {
        entries.forEach((entry) => {
            if (entry.isIntersecting) {
                entry.target.classList.add('visible');
                currentObserver.unobserve(entry.target);
            }
        });
    }, { threshold: 0.12 });

    observer.observe(element);
});

document.querySelectorAll('[data-nav-dropdown]').forEach((dropdown) => {
    const toggle = dropdown.querySelector('.nav-dropdown-toggle');
    if (!toggle) return;

    function close() {
        dropdown.classList.remove('open');
        toggle.setAttribute('aria-expanded', 'false');
    }

    function open() {
        dropdown.classList.add('open');
        toggle.setAttribute('aria-expanded', 'true');
    }

    toggle.addEventListener('click', (e) => {
        e.preventDefault();
        e.stopPropagation();
        dropdown.classList.contains('open') ? close() : open();
    });

    document.addEventListener('click', (e) => {
        if (!dropdown.classList.contains('open')) return;
        if (dropdown.contains(e.target)) return;
        close();
    });

    document.addEventListener('keydown', (e) => {
        if (e.key !== 'Escape') return;
        if (!dropdown.classList.contains('open')) return;
        close();
    });
});

// Modal xác nhận/cảnh báo dùng chung (thay confirm()/alert() trình duyệt).
// shopConfirm(message).then(ok => ...); shopAlert(message) chỉ cần bấm OK.
(function () {
    const modal = document.getElementById('shopConfirmModal');
    if (!modal) return;

    const titleEl = document.getElementById('shopConfirmTitle');
    const messageEl = document.getElementById('shopConfirmMessage');
    const okBtn = document.getElementById('shopConfirmOk');
    const cancelBtn = document.getElementById('shopConfirmCancel');
    const closeBtn = document.getElementById('shopConfirmClose');

    let resolveFn = null;

    function settle(result) {
        modal.classList.remove('active');
        const fn = resolveFn;
        resolveFn = null;
        if (fn) fn(result);
    }

    function open(message, options) {
        options = options || {};
        if (titleEl) titleEl.textContent = options.title || 'Xác nhận';
        if (messageEl) messageEl.textContent = message || '';
        if (okBtn) okBtn.textContent = options.confirmText || 'Xác nhận';
        if (cancelBtn) {
            cancelBtn.textContent = options.cancelText || 'Hủy';
            cancelBtn.style.display = options.alertOnly ? 'none' : '';
        }
        return new Promise((resolve) => {
            resolveFn = resolve;
            modal.classList.add('active');
            if (okBtn) okBtn.focus();
        });
    }

    window.shopConfirm = function (message, options) { return open(message, options); };
    window.shopAlert = function (message, options) {
        options = options || {};
        options.alertOnly = true;
        options.confirmText = options.confirmText || 'Đã hiểu';
        return open(message, options);
    };

    if (okBtn) okBtn.addEventListener('click', () => settle(true));
    if (cancelBtn) cancelBtn.addEventListener('click', () => settle(false));
    if (closeBtn) closeBtn.addEventListener('click', () => settle(false));
    modal.addEventListener('click', (e) => { if (e.target === modal) settle(false); });
    document.addEventListener('keydown', (e) => {
        if (e.key === 'Escape' && modal.classList.contains('active')) settle(false);
    });

    // Form xác nhận chung: <form data-confirm="Nội dung?"> thay confirm() trình duyệt.
    document.addEventListener('submit', function (event) {
        const form = event.target;
        if (!form || !form.getAttribute || !form.getAttribute('data-confirm')) return;
        if (form.dataset.confirmAccepted === '1') return;
        event.preventDefault();
        window.shopConfirm(form.getAttribute('data-confirm')).then((confirmed) => {
            if (!confirmed) return;
            form.dataset.confirmAccepted = '1';
            setTimeout(() => { delete form.dataset.confirmAccepted; }, 0);
            if (form.requestSubmit) form.requestSubmit(); else form.submit();
        });
    });
})();

// Sao chép nhanh thông tin chuyển khoản QR: <button data-copy="...">.
document.addEventListener('click', function (event) {
    const btn = event.target.closest('[data-copy]');
    if (!btn) return;
    const text = btn.getAttribute('data-copy') || '';
    if (!text) return;
    const done = function () {
        const original = btn.textContent;
        btn.textContent = 'Đã chép';
        setTimeout(function () { btn.textContent = original; }, 1500);
    };
    if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).then(done).catch(function () { fallbackCopy(text, done); });
    } else {
        fallbackCopy(text, done);
    }
});

function fallbackCopy(text, done) {
    const ta = document.createElement('textarea');
    ta.value = text;
    ta.style.position = 'fixed';
    ta.style.opacity = '0';
    document.body.appendChild(ta);
    ta.select();
    try { document.execCommand('copy'); } catch (e) { /* bỏ qua */ }
    document.body.removeChild(ta);
    done();
}
