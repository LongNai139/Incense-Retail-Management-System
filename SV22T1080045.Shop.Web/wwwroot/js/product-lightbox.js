// Lightbox ảnh sản phẩm — chỉ chạy trên trang chi tiết (Home/Details).
// Tái sử dụng đúng danh sách ảnh của gallery (.gallery-thumb[data-image-url])
// và fallback /images/products/no-image.jpg giống markup gốc, không đụng tới
// lazy loading hay onerror của trang.
(function () {
    'use strict';

    var mainBox = document.getElementById('mainImage');
    if (!mainBox) return;

    var FALLBACK_IMAGE = '/images/products/no-image.jpg';

    var pageThumbs = Array.prototype.slice.call(
        document.querySelectorAll('.gallery-thumb[data-image-url]')
    );

    var images = pageThumbs.map(function (thumb) {
        return {
            url: thumb.getAttribute('data-image-url') || '',
            name: thumb.getAttribute('data-product-name') || ''
        };
    }).filter(function (item) { return item.url; });

    // Đảm bảo ảnh chính luôn có trong danh sách lightbox kể cả khi
    // galleryImages không chứa ImageUrl.
    var mainImg = mainBox.querySelector('img');
    var mainSrc = mainImg ? (mainImg.getAttribute('src') || '') : '';
    if (mainSrc && !images.some(function (item) { return item.url === mainSrc; })) {
        images.unshift({ url: mainSrc, name: mainImg.getAttribute('alt') || '' });
    }
    if (!images.length) return;

    // ---- Dựng DOM lightbox ----
    var overlay = document.createElement('div');
    overlay.className = 'plb-overlay';
    overlay.setAttribute('role', 'dialog');
    overlay.setAttribute('aria-modal', 'true');
    overlay.setAttribute('aria-label', 'Xem ảnh sản phẩm');
    overlay.innerHTML =
        '<div class="plb-dialog">' +
            '<button type="button" class="plb-close" aria-label="Đóng">&times;</button>' +
            '<button type="button" class="plb-nav plb-prev" aria-label="Ảnh trước">&#8249;</button>' +
            '<figure class="plb-figure">' +
                '<img class="plb-img" alt="" />' +
                '<figcaption class="plb-caption"></figcaption>' +
            '</figure>' +
            '<button type="button" class="plb-nav plb-next" aria-label="Ảnh sau">&#8250;</button>' +
            '<div class="plb-thumbs" role="list"></div>' +
        '</div>';

    document.body.appendChild(overlay);

    var dialog = overlay.querySelector('.plb-dialog');
    var imgEl = overlay.querySelector('.plb-img');
    var captionEl = overlay.querySelector('.plb-caption');
    var thumbsWrap = overlay.querySelector('.plb-thumbs');
    var closeBtn = overlay.querySelector('.plb-close');
    var prevBtn = overlay.querySelector('.plb-prev');
    var nextBtn = overlay.querySelector('.plb-next');

    var current = 0;
    var lastFocused = null;
    var previousOverflow = '';
    var thumbButtons = [];

    images.forEach(function (item, index) {
        var btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'plb-thumb';
        btn.setAttribute('role', 'listitem');
        btn.setAttribute('aria-label', 'Ảnh ' + (index + 1));
        var thumbImg = document.createElement('img');
        thumbImg.src = item.url;
        thumbImg.alt = '';
        thumbImg.loading = 'lazy';
        thumbImg.onerror = function () { thumbImg.onerror = null; thumbImg.src = FALLBACK_IMAGE; };
        btn.appendChild(thumbImg);
        btn.addEventListener('click', function () { select(index); });
        thumbsWrap.appendChild(btn);
        thumbButtons.push(btn);
    });

    // Đồng bộ thumbnail active của trang: ưu tiên click thumb tương ứng
    // (tái dùng setMainImage có sẵn), không khớp thì tự cập nhật #mainImage
    // và xóa trạng thái active cũ.
    function syncPage(image) {
        var match = pageThumbs.filter(function (thumb) {
            return thumb.getAttribute('data-image-url') === image.url;
        })[0];
        if (match) {
            match.click();
            return;
        }
        var target = mainBox.querySelector('img');
        if (target) {
            target.src = image.url;
            target.alt = image.name;
        }
        pageThumbs.forEach(function (thumb) { thumb.classList.remove('active'); });
    }

    function select(index) {
        if (!images.length) return;
        current = (index + images.length) % images.length;
        var item = images[current];
        imgEl.src = item.url;
        imgEl.alt = item.name || 'Ảnh sản phẩm';
        imgEl.onerror = function () { imgEl.onerror = null; imgEl.src = FALLBACK_IMAGE; };
        captionEl.textContent = item.name || '';
        thumbButtons.forEach(function (btn, i) {
            btn.classList.toggle('active', i === current);
        });
        syncPage(item);
    }

    function indexOfMain() {
        // Truy vấn lại mỗi lần mở: setMainImage thay innerHTML của #mainImage
        // nên node img cũ không còn hợp lệ.
        var currentMainImg = mainBox.querySelector('img');
        var src = currentMainImg ? (currentMainImg.getAttribute('src') || '') : '';
        var bySrc = images.findIndex(function (item) { return item.url === src; });
        if (bySrc >= 0) return bySrc;
        var active = pageThumbs.findIndex(function (thumb) {
            return thumb.classList.contains('active');
        });
        var activeUrl = active >= 0 ? pageThumbs[active].getAttribute('data-image-url') : '';
        var byActive = images.findIndex(function (item) { return item.url === activeUrl; });
        return byActive >= 0 ? byActive : 0;
    }

    function open() {
        if (overlay.classList.contains('open')) return;
        overlay.classList.add('open');
        overlay.style.display = 'flex';
        lastFocused = document.activeElement;
        previousOverflow = document.body.style.overflow;
        document.body.style.overflow = 'hidden';
        select(indexOfMain());
        closeBtn.focus();
    }

    function close() {
        if (!overlay.classList.contains('open')) return;
        overlay.classList.remove('open');
        overlay.style.display = 'none';
        document.body.style.overflow = previousOverflow;
        if (lastFocused && lastFocused.focus) lastFocused.focus();
    }

    // Click ảnh chính hoặc nút phóng to → mở lightbox.
    document.addEventListener('click', function (event) {
        var target = event.target;
        if (!target || !target.closest) return;
        if (target.closest('#mainImage .gallery-zoom') || target.closest('#mainImage img')) {
            event.preventDefault();
            open();
        }
    });

    overlay.addEventListener('click', function (event) {
        if (event.target === overlay) close();
    });
    dialog.addEventListener('click', function (event) { event.stopPropagation(); });

    closeBtn.addEventListener('click', close);
    prevBtn.addEventListener('click', function () { select(current - 1); });
    nextBtn.addEventListener('click', function () { select(current + 1); });

    document.addEventListener('keydown', function (event) {
        if (!overlay.classList.contains('open')) return;
        if (event.key === 'Escape') {
            event.preventDefault();
            close();
        } else if (event.key === 'ArrowLeft') {
            event.preventDefault();
            select(current - 1);
        } else if (event.key === 'ArrowRight') {
            event.preventDefault();
            select(current + 1);
        }
    });

    // Trạng thái ẩn mặc định — CSS .plb-overlay đã fixed; JS điều khiển display.
    overlay.style.display = 'none';
})();
