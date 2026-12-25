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
