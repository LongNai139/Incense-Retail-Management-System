// Hành vi khung app admin: sidebar mobile, dropdown tài khoản,
// cảnh báo đóng được, modal xác nhận (window.adminConfirm).
(function () {
    'use strict';

    // ---- Thanh bên mobile ----
    var shell = document.querySelector('.adm-shell');
    var overlay = document.querySelector('.adm-nav-overlay');

    function closeNav() {
        if (!shell) return;
        shell.classList.remove('nav-open');
        if (overlay) overlay.classList.remove('show');
    }

    document.querySelectorAll('[data-adm-menu-toggle]').forEach(function (btn) {
        btn.addEventListener('click', function () {
            if (!shell) return;
            var open = shell.classList.toggle('nav-open');
            if (overlay) overlay.classList.toggle('show', open);
        });
    });

    if (overlay) overlay.addEventListener('click', closeNav);
    // Đóng drawer sau khi chọn mục menu trên mobile
    document.querySelectorAll('.adm-sidebar a').forEach(function (link) {
        link.addEventListener('click', closeNav);
    });

    // ---- Nhóm menu sidebar: mỗi lúc chỉ một nhóm mở ----
    document.querySelectorAll('.adm-nav-group').forEach(function (group) {
        group.addEventListener('toggle', function () {
            if (!group.open) return;
            document.querySelectorAll('.adm-nav-group[open]').forEach(function (other) {
                if (other !== group) other.open = false;
            });
        });
    });

    // ---- Dropdown / popover (tài khoản topbar, âm báo…) ----
    document.querySelectorAll('[data-adm-dropdown]').forEach(function (dropdown) {
        var toggle = dropdown.querySelector('[data-adm-dropdown-toggle]')
            || dropdown.querySelector('.adm-dropdown-toggle');
        if (!toggle) return;

        function close() {
            dropdown.classList.remove('open');
            toggle.setAttribute('aria-expanded', 'false');
        }
        function open() {
            dropdown.classList.add('open');
            toggle.setAttribute('aria-expanded', 'true');
        }

        toggle.addEventListener('click', function (e) {
            e.preventDefault();
            e.stopPropagation();
            dropdown.classList.contains('open') ? close() : open();
        });

        document.addEventListener('click', function (e) {
            if (!dropdown.classList.contains('open')) return;
            if (dropdown.contains(e.target)) return;
            close();
        });
        document.addEventListener('keydown', function (e) {
            if (e.key === 'Escape' && dropdown.classList.contains('open')) close();
        });
    });

    // ---- Đóng alert flash ----
    document.querySelectorAll('[data-adm-dismiss]').forEach(function (btn) {
        btn.addEventListener('click', function () {
            var alert = btn.closest('.adm-flash, .adm-alert');
            if (alert) alert.remove();
        });
    });

    // ---- Ô ngày hiển thị dd/MM/yyyy → hidden ISO yyyy-MM-dd ----
    // Ô text [data-adm-date-text] đi kèm hidden [data-adm-date-value] trong cùng .adm-field.
    // Server nhận định dạng cũ (yyyy-MM-dd), không đổi binding.
    document.querySelectorAll('[data-adm-date-text]').forEach(function (text) {
        var field = text.closest('.adm-field') || text.parentElement;
        var hidden = field ? field.querySelector('[data-adm-date-value]') : null;
        if (!hidden) return;

        function sync() {
            var m = /^(\d{1,2})\/(\d{1,2})\/(\d{4})$/.exec(text.value.trim());
            if (!m) { hidden.value = ''; text.classList.add('is-invalid'); return; }
            var d = new Date(+m[3], +m[2] - 1, +m[1]);
            var valid = d.getFullYear() === +m[3] && d.getMonth() === +m[2] - 1 && d.getDate() === +m[1];
            if (!valid) { hidden.value = ''; text.classList.add('is-invalid'); return; }
            text.classList.remove('is-invalid');
            hidden.value = m[3] + '-' + String(+m[2]).padStart(2, '0') + '-' + String(+m[1]).padStart(2, '0');
        }

        text.addEventListener('input', sync);
        text.addEventListener('change', sync);
    });

    // ---- Select tự submit khi đổi (vd chọn năm trong _PeriodSwitcher compact) ----
    document.querySelectorAll('select[data-adm-autosubmit]').forEach(function (select) {
        select.addEventListener('change', function () {
            var form = select.closest('form');
            if (!form) return;
            if (form.requestSubmit) form.requestSubmit(); else form.submit();
        });
    });

    // ---- Modal xác nhận dùng chung ----
    // Dùng: adminConfirm('Nội dung?').then(ok => { if (ok) ... });
    var modal = document.getElementById('admConfirmModal');
    if (modal) {
        var messageEl = document.getElementById('admConfirmMessage');
        var okBtn = document.getElementById('admConfirmOk');
        var cancelBtn = document.getElementById('admConfirmCancel');
        var closeBtn = document.getElementById('admConfirmClose');
        var titleEl = document.getElementById('admConfirmTitle');
        var resolveFn = null;

        function settle(result) {
            modal.classList.remove('active');
            var fn = resolveFn;
            resolveFn = null;
            if (fn) fn(result);
        }

        window.adminConfirm = function (message, options) {
            options = options || {};
            if (messageEl) messageEl.textContent = message || '';
            if (titleEl) titleEl.textContent = options.title || 'Xác nhận';
            if (okBtn) okBtn.textContent = options.confirmText || 'Xác nhận';
            if (cancelBtn) cancelBtn.textContent = options.cancelText || 'Hủy';
            return new Promise(function (resolve) {
                resolveFn = resolve;
                modal.classList.add('active');
                if (okBtn) okBtn.focus();
            });
        };

        if (okBtn) okBtn.addEventListener('click', function () { settle(true); });
        if (cancelBtn) cancelBtn.addEventListener('click', function () { settle(false); });
        if (closeBtn) closeBtn.addEventListener('click', function () { settle(false); });
        modal.addEventListener('click', function (e) { if (e.target === modal) settle(false); });
        document.addEventListener('keydown', function (e) {
            if (e.key === 'Escape' && modal.classList.contains('active')) settle(false);
        });
    }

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
})();
