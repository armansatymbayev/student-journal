// Сворачивание сайдбара (состояние хранится в браузере)
(() => {
    const app = document.getElementById('app');
    const btn = document.querySelector('[data-sidebar-toggle]');
    if (!app || !btn) return;
    const sync = () => {
        const collapsed = app.classList.contains('sidebar-collapsed');
        const label = collapsed ? 'Развернуть меню' : 'Свернуть меню';
        btn.dataset.tooltip = label;
        btn.setAttribute('aria-label', label);
    };
    btn.addEventListener('click', () => {
        app.classList.toggle('sidebar-collapsed');
        try { localStorage.setItem('sidebar-collapsed', app.classList.contains('sidebar-collapsed') ? '1' : '0'); } catch (e) {}
        sync();
    });
    sync();
})();

// Меню пользователя закрывается кликом вне его и по Esc
(() => {
    const menu = document.querySelector('.user-menu');
    if (!menu) return;
    document.addEventListener('click', e => { if (menu.open && !menu.contains(e.target)) menu.open = false; });
    document.addEventListener('keydown', e => { if (e.key === 'Escape') menu.open = false; });
})();

// Формы пользователя: показываем только поля выбранной роли
document.addEventListener('DOMContentLoaded', () => {
    document.querySelectorAll('[data-role-form]').forEach(form => {
        const role = form.querySelector('[name="Role"]');
        const sync = () => form.querySelectorAll('[data-role-only]').forEach(el => { el.hidden = el.dataset.roleOnly !== role.value; });
        role.addEventListener('change', sync);
        sync();
    });
});

// «Сохранить в PDF» — печатное окно браузера
document.addEventListener('click', e => { if (e.target.closest('[data-print]')) window.print(); });

// Таблицы: вкладки, поиск, фильтры и страницы (все строки уже на странице)
document.querySelectorAll('[data-table]').forEach(function (root) {
    var rows = Array.prototype.slice.call(root.querySelectorAll('tbody tr[data-row]'));
    var size = parseInt(root.getAttribute('data-page-size') || '10', 10);
    var search = root.querySelector('[data-search]');
    var filters = Array.prototype.slice.call(root.querySelectorAll('select[data-filter]'));
    var info = root.querySelector('[data-info]');
    var pager = root.querySelector('[data-pager]');
    var none = root.querySelector('[data-none]');
    var page = 1;

    // значения фильтров берём из самих строк
    filters.forEach(function (sel) {
        var key = sel.getAttribute('data-filter'), seen = [];
        rows.forEach(function (r) {
            (r.getAttribute('data-' + key) || '').split('|').forEach(function (v) {
                if (v && seen.indexOf(v) < 0) seen.push(v);
            });
        });
        seen.sort(function (a, b) { return a.localeCompare(b, 'ru'); });
        seen.forEach(function (v) { sel.add(new Option(v, v)); });
    });

    function pages(total) {
        if (total <= 5) return Array.from({ length: total }, function (_, i) { return i + 1; });
        if (page <= 3) return [1, 2, 3, '…', total];
        if (page >= total - 2) return [1, '…', total - 2, total - 1, total];
        return [1, '…', page, '…', total];
    }
    function button(label, target, disabled) {
        var b = document.createElement('button');
        b.type = 'button';
        b.innerHTML = label;
        b.disabled = disabled;
        if (target === page && !disabled) b.className = 'active';
        b.addEventListener('click', function () { page = target; render(); });
        pager.appendChild(b);
    }
    function render() {
        var q = search ? search.value.trim().toLowerCase() : '';
        var old = root.querySelector('[data-archived]');
        var found = rows.filter(function (r) {
            if (r.hasAttribute('data-old') && !(old && old.checked)) return false;
            if (q && r.textContent.toLowerCase().indexOf(q) < 0) return false;
            return filters.every(function (sel) {
                return !sel.value || (r.getAttribute('data-' + sel.getAttribute('data-filter')) || '').split('|').indexOf(sel.value) >= 0;
            });
        });
        var total = Math.max(1, Math.ceil(found.length / size));
        if (page > total) page = total;
        // на телефоне вместо страниц кнопка «Показать ещё»
        var phone = window.matchMedia('(max-width: 600px)').matches;
        var from = phone ? 0 : (page - 1) * size;
        var shown = found.slice(from, phone ? page * size : from + size);
        rows.forEach(function (r) { r.hidden = shown.indexOf(r) < 0; });
        if (none) none.hidden = found.length > 0;
        if (info) info.textContent = found.length ? 'Показано ' + (from + 1) + '–' + (from + shown.length) + ' из ' + found.length : '';
        filters.forEach(function (sel) { sel.parentElement.classList.toggle('is-set', !!sel.value); });
        if (!pager) return;
        pager.innerHTML = '';
        if (phone) {
            if (page < total) {
                button('Показать ещё', page + 1, false);
                pager.lastChild.classList.add('more');
            }
            return;
        }
        if (total < 2) return;
        button('<i class="ph ph-caret-left"></i>', page - 1, page === 1);
        pages(total).forEach(function (p) { button(String(p), p === '…' ? page : p, p === '…'); });
        button('<i class="ph ph-caret-right"></i>', page + 1, page === total);
    }
    if (search) search.addEventListener('input', function () { page = 1; render(); });
    var archived = root.querySelector('[data-archived]');
    if (archived) archived.addEventListener('change', function () { page = 1; render(); });
    filters.forEach(function (sel) { sel.addEventListener('change', function () { page = 1; render(); }); });
    render();
});

// Телефон: строки таблиц показываются карточками, поэтому каждой ячейке нужна подпись колонки
document.querySelectorAll('table.tbl, .groups table').forEach(function (table) {
    var heads = Array.prototype.map.call(table.querySelectorAll('thead th'), function (th) { return th.textContent.trim(); });
    table.querySelectorAll('tbody tr').forEach(function (row) {
        Array.prototype.forEach.call(row.children, function (cell, i) {
            if (cell.classList.contains('empty')) return;
            cell.setAttribute('data-label', heads[i] || '');
            var badge = i > 0 && !row.querySelector('[data-badge]') && cell.querySelector(':scope > .pill, :scope > .pill-select:not(.grade-select)');
            if (badge && !cell.querySelector('.chips')) cell.setAttribute('data-badge', '');
        });
    });
});

// Строка таблицы ведёт на карточку
document.addEventListener('click', function (e) {
    var row = e.target.closest('tr[data-href]');
    if (row && !e.target.closest('a, button, input, select, label')) location.href = row.getAttribute('data-href');
});

// Вкладки, переключающие блоки на одной странице
document.addEventListener('click', function (e) {
    var tab = e.target.closest('[data-tab]');
    if (!tab) return;
    tab.parentElement.querySelectorAll('[data-tab]').forEach(function (t) { t.classList.toggle('active', t === tab); });
    document.querySelectorAll('[data-tab-panel]').forEach(function (p) {
        p.hidden = p.getAttribute('data-tab-panel') !== tab.getAttribute('data-tab');
    });
});

// Поиск в верхней панели фильтрует таблицу на странице
document.addEventListener('input', function (e) {
    if (!e.target.matches('[data-global-search]')) return;
    var local = document.querySelector('[data-table]:not([hidden]) [data-search]');
    if (local) { local.value = e.target.value; local.dispatchEvent(new Event('input')); }
});

// Телефон: системный выбор месяца открывается по клику на всю кнопку
document.addEventListener('click', function (e) {
    if (e.target.matches('.month-btn input') && e.target.showPicker) {
        try { e.target.showPicker(); } catch (err) { }
    }
});

