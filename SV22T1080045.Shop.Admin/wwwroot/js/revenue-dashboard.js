/* Dashboard "Báo cáo doanh thu tổng hợp" — đọc JSON #revenue-dashboard-data,
   render Chart.js 4 cấp (ngày/tháng/quý/năm) + bảng chi tiết cùng dữ liệu. */
(function () {
    'use strict';

    var el = document.getElementById('revenue-dashboard-data');
    var canvas = document.getElementById('revenueDashboardChart');
    if (!el || !canvas || typeof Chart === 'undefined') return;

    var data;
    try { data = JSON.parse(el.textContent); } catch (e) { return; }

    var culture = 'vi-VN';
    var css = getComputedStyle(document.documentElement);
    function cssVar(name, fallback) {
        return (css.getPropertyValue(name) || '').trim() || fallback;
    }
    var C = {
        primary: cssVar('--adm-primary', '#503722'),
        accent: cssVar('--adm-accent-strong', '#8A6224'),
        accentSoft: cssVar('--adm-accent-soft', '#F3E6CC'),
        info: cssVar('--adm-info', '#47657C'),
        muted: cssVar('--adm-text-muted', '#8A7868'),
        faint: cssVar('--adm-text-faint', '#B3A28E'),
        grid: cssVar('--adm-border', '#E8DDCC'),
        textMuted: cssVar('--adm-text-muted', '#8A7868')
    };

    /* ---------- helpers ---------- */

    function compactMoney(v) {
        if (v === null || v === undefined) return '—';
        var abs = Math.abs(v);
        if (abs >= 1e9) return (v / 1e9).toLocaleString(culture, { maximumFractionDigits: 2 }) + ' Tỷ';
        if (abs >= 1e6) return (v / 1e6).toLocaleString(culture, { maximumFractionDigits: 1 }) + ' Tr';
        return Math.round(v).toLocaleString(culture, { maximumFractionDigits: 0 }) + 'đ';
    }
    function pct1(v) { return v === null || v === undefined ? '—' : (v >= 0 ? '+' : '') + v.toFixed(1).replace('.', ',') + '%'; }

    // Trung bình trượt 7 ngày (gồm ngày hiện tại), khớp mẫu mockup.
    function movingAverage7(values) {
        return values.map(function (_, i) {
            var start = Math.max(0, i - 6);
            var sum = 0;
            for (var j = start; j <= i; j++) sum += values[j];
            return sum / (i - start + 1);
        });
    }

    var GRANULARITIES = {
        day: {
            title: 'Nhịp độ bán hàng 30 ngày gần nhất',
            desc: 'Doanh thu từng ngày và đường trung bình trượt 7 ngày để thấy xu hướng thực sự.',
            unit: 'Triệu VNĐ',
            divisor: 1e6,
            seriesKey: 'daily',
            fullLabel: function (l) { return 'Ngày ' + l + '/' + data.year; },
            datasets: function (s) {
                return [
                    {
                        key: 'daily', label: 'Doanh thu từng ngày',
                        data: s.actual, kind: 'thin'
                    },
                    {
                        key: 'ma', label: 'Trung bình trượt 7 ngày (7-day MA)',
                        data: movingAverage7(s.actual), kind: 'primary'
                    },
                    {
                        key: 'target', label: 'Mục tiêu ngày',
                        data: s.target, kind: 'target'
                    }
                ];
            }
        },
        month: {
            title: 'Xu hướng doanh thu theo tháng (T1 – T12/' + data.year + ')',
            desc: 'So sánh doanh thu thực tế với mục tiêu KPI và cùng kỳ năm trước.',
            unit: 'Tỷ VNĐ',
            divisor: 1e9,
            seriesKey: 'monthly',
            fullLabel: function (l) { return 'Tháng ' + l.substring(1) + '/' + data.year; },
            datasets: function (s) {
                return [
                    { key: 'actual', label: 'Thực tế ' + data.year, data: s.actual, kind: 'primary', compare: 'lastYear' },
                    { key: 'target', label: 'Mục tiêu KPI', data: s.target, kind: 'target' },
                    { key: 'lastYear', label: 'Cùng kỳ ' + (data.year - 1), data: s.lastYear, kind: 'lastYear' }
                ];
            }
        },
        quarter: {
            title: 'Doanh thu theo quý (Q1 – Q4/' + data.year + ')',
            desc: 'So sánh doanh thu thực tế với mục tiêu quý và cùng kỳ năm trước.',
            unit: 'Tỷ VNĐ',
            divisor: 1e9,
            seriesKey: 'quarterly',
            fullLabel: function (l) { return 'Quý ' + l.substring(1) + ' / ' + data.year; },
            datasets: function (s) {
                return [
                    { key: 'actual', label: 'Thực tế ' + data.year, data: s.actual, kind: 'primary', compare: 'lastYear' },
                    { key: 'target', label: 'Mục tiêu quý', data: s.target, kind: 'target' },
                    { key: 'lastYear', label: 'Cùng kỳ ' + (data.year - 1), data: s.lastYear, kind: 'lastYear' }
                ];
            }
        },
        year: {
            title: 'Doanh thu theo năm',
            desc: 'Doanh thu thực tế các năm gần nhất so với mục tiêu năm.',
            unit: 'Tỷ VNĐ',
            divisor: 1e9,
            seriesKey: 'yearly',
            fullLabel: function (l) { return 'Năm ' + l; },
            datasets: function (s) {
                return [
                    { key: 'actual', label: 'Thực tế', data: s.actual, kind: 'primary', compare: 'lastYear' },
                    { key: 'target', label: 'Mục tiêu năm', data: s.target, kind: 'target' },
                    { key: 'lastYear', label: 'Năm liền trước', data: s.lastYear, kind: 'lastYear' }
                ];
            }
        }
    };

    var KIND_STYLE = {
        primary: function () {
            return {
                borderColor: C.primary,
                backgroundColor: C.accentSoft,
                borderWidth: 2.5,
                pointRadius: 3,
                pointHoverRadius: 6,
                pointBackgroundColor: '#FFFFFF',
                pointBorderColor: C.primary,
                pointBorderWidth: 2,
                fill: true,
                tension: 0.3
            };
        },
        thin: function () {
            return {
                borderColor: C.muted,
                borderWidth: 1.5,
                pointRadius: 0,
                pointHoverRadius: 4,
                fill: false,
                tension: 0.3
            };
        },
        target: function () {
            return {
                borderColor: C.faint,
                borderWidth: 1.5,
                borderDash: [6, 5],
                pointRadius: 0,
                pointHoverRadius: 4,
                fill: false,
                tension: 0.3
            };
        },
        lastYear: function () {
            return {
                borderColor: C.info,
                borderWidth: 1.5,
                pointRadius: 2,
                pointHoverRadius: 4,
                fill: false,
                tension: 0.3
            };
        }
    };

    /* ---------- state ---------- */

    var state = { granularity: 'month', visible: {} };
    var chart = null;
    var currentSeries = null;
    var currentDefs = null;

    function seriesFor(granularity) {
        return data[GRANULARITIES[granularity].seriesKey];
    }

    function buildDatasets(granularity) {
        var s = seriesFor(granularity);
        var defs = GRANULARITIES[granularity].datasets(s);
        currentDefs = defs;
        // mặc định hiện tất cả
        defs.forEach(function (d, i) { state.visible[granularity + ':' + i] = state.visible[granularity + ':' + i] !== false; });
        return defs.map(function (d, i) {
            var style = KIND_STYLE[d.kind]();
            style.label = d.label;
            style.data = d.data.map(function (v) { return v === null || v === undefined ? null : v; });
            style._key = d.key;
            style._index = i;
            style._granularity = granularity;
            return style;
        });
    }

    function renderChart() {
        var g = GRANULARITIES[state.granularity];
        var s = seriesFor(state.granularity);
        currentSeries = s;

        document.getElementById('rd-chart-title').textContent = g.title;
        document.getElementById('rd-chart-desc').textContent = g.desc;
        document.getElementById('rd-chart-unit').textContent = 'Đơn vị: ' + g.unit;

        var ctx = canvas.getContext('2d');
        var datasets = buildDatasets(state.granularity);

        renderSeriesToggles();

        if (chart) chart.destroy();
        chart = new Chart(ctx, {
            type: 'line',
            data: { labels: s.labels, datasets: datasets },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                interaction: { mode: 'index', intersect: false },
                plugins: {
                    legend: { display: false },
                    tooltip: {
                        callbacks: {
                            title: function (items) {
                                var i = items[0].dataIndex;
                                return g.fullLabel(s.labels[i]);
                            },
                            label: function (item) {
                                var lines = [' ' + item.dataset.label + ': ' + compactMoney(item.parsed.y)];
                                var idx = item.dataIndex;
                                var ds = item.dataset;
                                // % đạt mục tiêu cho đường thực tế
                                if (ds._key === 'actual' || ds._key === 'ma' || ds._key === 'daily') {
                                    var tv = s.target && s.target[idx];
                                    if (tv > 0 && item.parsed.y !== null) {
                                        lines.push('    Đạt KPI: ' + pct1(item.parsed.y / tv * 100));
                                    }
                                }
                                // so với cùng kỳ cho đường thực tế
                                if (ds._key === 'actual' && s.lastYear && s.lastYear[idx] > 0 && item.parsed.y !== null) {
                                    var ly = s.lastYear[idx];
                                    lines.push('    Cùng kỳ: ' + compactMoney(ly) + ' (' + pct1((item.parsed.y - ly) / ly * 100) + ')');
                                }
                                return lines;
                            }
                        }
                    }
                },
                scales: {
                    x: { grid: { display: false }, ticks: { color: C.textMuted, font: { size: 11 }, maxTicksLimit: 12 } },
                    y: {
                        beginAtZero: true,
                        grid: { color: C.grid },
                        ticks: {
                            color: C.textMuted,
                            font: { size: 11 },
                            callback: function (v) {
                                var scaled = v / g.divisor;
                                return scaled.toLocaleString(culture, { maximumFractionDigits: g.divisor === 1e6 ? 0 : 1 });
                            }
                        }
                    }
                }
            }
        });

        renderTable();
    }

    function renderSeriesToggles() {
        var wrap = document.getElementById('rd-series-toggles');
        wrap.innerHTML = '';
        var g = state.granularity + ':';
        currentDefs.forEach(function (d, i) {
            var btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'adm-series-pill';
            var visible = state.visible[g + i] !== false;
            btn.setAttribute('aria-pressed', visible ? 'true' : 'false');
            var swatch = document.createElement('span');
            swatch.className = 'adm-series-swatch';
            var color = d.kind === 'primary' || d.kind === 'ma' ? C.primary
                : d.kind === 'target' ? C.faint
                : d.kind === 'lastYear' ? C.info : C.muted;
            swatch.style.background = d.kind === 'target' ? 'transparent' : color;
            swatch.style.borderTopStyle = d.kind === 'target' ? 'dashed' : 'solid';
            swatch.style.borderTopColor = color;
            btn.appendChild(swatch);
            btn.appendChild(document.createTextNode(d.label));
            btn.addEventListener('click', function () {
                state.visible[g + i] = !visible;
                chart.setDatasetVisibility(i, state.visible[g + i]);
                chart.update();
                renderSeriesToggles();
            });
            wrap.appendChild(btn);
        });
    }

    function renderTable() {
        var g = GRANULARITIES[state.granularity];
        var s = seriesFor(state.granularity);
        var tbody = document.getElementById('rd-table-body');
        tbody.innerHTML = '';

        for (var i = 0; i < s.labels.length; i++) {
            var tr = document.createElement('tr');
            var target = s.target ? s.target[i] : null;
            var lastYear = s.lastYear ? s.lastYear[i] : 0;
            var actual = s.actual[i];
            var yoy = lastYear > 0 && actual !== null ? (actual - lastYear) / lastYear * 100 : null;

            tr.innerHTML =
                '<td>' + g.fullLabel(s.labels[i]) + '</td>' +
                '<td class="adm-num">' + compactMoney(actual) + '</td>' +
                '<td class="adm-num">' + (target > 0 ? compactMoney(target) : '—') + '</td>' +
                '<td class="adm-num">' + (target > 0 ? pct1(actual / target * 100) : '—') + '</td>' +
                '<td class="adm-num">' + (lastYear > 0 ? compactMoney(lastYear) + ' <small>(' + pct1(yoy) + ')</small>' : '—') + '</td>';
            tbody.appendChild(tr);
        }
    }

    /* ---------- events ---------- */

    document.querySelectorAll('.rd-gran').forEach(function (btn) {
        btn.addEventListener('click', function () {
            document.querySelectorAll('.rd-gran').forEach(function (b) { b.classList.remove('is-active'); });
            btn.classList.add('is-active');
            state.granularity = btn.getAttribute('data-granularity');
            renderChart();
        });
    });

    // Thanh tiến độ KPI năm (width đặt bằng JS — tránh inline style trong view).
    document.querySelectorAll('.adm-progress[data-progress]').forEach(function (bar) {
        var inner = bar.querySelector('.adm-progress-bar');
        if (inner) inner.style.width = bar.getAttribute('data-progress') + '%';
    });

    renderChart();
})();
