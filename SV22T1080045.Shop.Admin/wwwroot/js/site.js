// Xem tài liệu tại https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// để biết cách cấu hình project bundle và minify static web assets.

// Viết mã JavaScript tại đây.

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

// Bootstrap 3/5 alert dismiss fallback (admin không load bootstrap.js)
document.querySelectorAll('[data-dismiss="alert"], [data-bs-dismiss="alert"]').forEach((button) => {
    button.addEventListener('click', () => {
        const alert = button.closest('.alert');
        if (alert) alert.remove();
    });
});

// Modal xác nhận dùng chung (thay confirm() trình duyệt).
// Dùng: adminConfirm('Nội dung?').then(ok => { if (ok) ... });
(function () {
    const modal = document.getElementById('adminConfirmModal');
    if (!modal) return;

    const messageEl = document.getElementById('adminConfirmMessage');
    const okBtn = document.getElementById('adminConfirmOk');
    const cancelBtn = document.getElementById('adminConfirmCancel');
    const closeBtn = document.getElementById('adminConfirmClose');

    let resolveFn = null;

    function settle(result) {
        modal.classList.remove('active');
        const fn = resolveFn;
        resolveFn = null;
        if (fn) fn(result);
    }

    window.adminConfirm = function (message, options) {
        options = options || {};
        if (messageEl) messageEl.textContent = message || '';
        const titleEl = document.getElementById('adminConfirmTitle');
        if (titleEl) titleEl.textContent = options.title || 'Xác nhận';
        if (okBtn) okBtn.textContent = options.confirmText || 'Xác nhận';
        return new Promise((resolve) => {
            resolveFn = resolve;
            modal.classList.add('active');
            if (okBtn) okBtn.focus();
        });
    };

    if (okBtn) okBtn.addEventListener('click', () => settle(true));
    if (cancelBtn) cancelBtn.addEventListener('click', () => settle(false));
    if (closeBtn) closeBtn.addEventListener('click', () => settle(false));
    modal.addEventListener('click', (e) => { if (e.target === modal) settle(false); });
    document.addEventListener('keydown', (e) => {
        if (e.key === 'Escape' && modal.classList.contains('active')) settle(false);
    });
})();

// Form xác nhận chung: <form data-confirm="Nội dung?"> thay confirm() trình duyệt.
document.addEventListener('submit', function (event) {
    var form = event.target;
    if (!form || !form.getAttribute || !form.getAttribute('data-confirm')) return;
    if (form.dataset.confirmAccepted === '1') return;
    event.preventDefault();
    if (typeof window.adminConfirm !== 'function') {
        if (form.requestSubmit) form.requestSubmit(); else form.submit();
        return;
    }
    window.adminConfirm(form.getAttribute('data-confirm')).then(function (confirmed) {
        if (!confirmed) return;
        form.dataset.confirmAccepted = '1';
        setTimeout(function () { delete form.dataset.confirmAccepted; }, 0);
        if (form.requestSubmit) form.requestSubmit(); else form.submit();
    });
});
