// Анимации и загрузка (Figma: Components → Motion)
(() => {
    const calm = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    const isFile = url => /export|download|template/i.test(url || ''); // скачивание не меняет страницу

    // ---------- полоса загрузки при переходе между страницами ----------
    const bar = document.createElement('div');
    bar.className = 'page-loader';
    bar.setAttribute('aria-hidden', 'true');
    document.body.appendChild(bar);
    let delay, safety, skipUntil = 0;
    const stop = () => { clearTimeout(delay); clearTimeout(safety); bar.classList.remove('is-on'); };
    const skip = () => { skipUntil = Date.now() + 1000; };

    document.addEventListener('click', e => {
        const a = e.target.closest('a[href]');
        if (a && (a.hasAttribute('download') || isFile(a.getAttribute('href')) || /^(mailto|tel):/i.test(a.getAttribute('href')))) skip();
    }, true);

    window.addEventListener('beforeunload', () => {
        if (Date.now() < skipUntil) return;
        stop();
        delay = setTimeout(() => bar.classList.add('is-on'), 150);
        safety = setTimeout(stop, 20000);
    });

    // ---------- кнопка с загрузкой и защита от повторной отправки ----------
    document.addEventListener('submit', e => {
        if (e.target.dataset.busy) { e.preventDefault(); e.stopImmediatePropagation(); }
    }, true);

    // на window — после всех проверок формы (пароли, подтверждение действия)
    window.addEventListener('submit', e => {
        const form = e.target, button = e.submitter;
        if (e.defaultPrevented || form.method === 'dialog') return;
        const action = (button && button.getAttribute('formaction')) || form.getAttribute('action') || '';
        const format = form.querySelector('[name="format"]');
        if (isFile(action) && !(format && format.value === 'pdf')) { skip(); return; }
        form.dataset.busy = '1';
        // формы с data-loading показывают спиннер сами (auth.js)
        if (!form.hasAttribute('data-loading') && button && button.classList.contains('btn')) button.classList.add('is-busy');
    });

    window.addEventListener('pageshow', () => {
        stop();
        document.querySelectorAll('form[data-busy]').forEach(f => delete f.dataset.busy);
        document.querySelectorAll('.is-busy').forEach(b => b.classList.remove('is-busy'));
    });

    // ---------- числа на карточках досчитываются ----------
    if (!calm) {
        document.querySelectorAll('.stat-value, .kpi-value').forEach(node => {
            const text = node.textContent;
            const m = node.children.length === 0 && text.match(/^(\s*)(\d+(?:[.,]\d+)?)([^\d]*)$/);
            if (!m) return;
            const [, before, raw, after] = m;
            const value = parseFloat(raw.replace(',', '.'));
            const digits = (raw.split(/[.,]/)[1] || '').length;
            const comma = raw.includes(',');
            let start;
            const step = now => {
                start ??= now;
                const t = Math.min(1, (now - start) / 500);
                if (t === 1) { node.textContent = text; return; }
                const shown = (value * (1 - Math.pow(1 - t, 3))).toFixed(digits);
                node.textContent = before + (comma ? shown.replace('.', ',') : shown) + after;
                requestAnimationFrame(step);
            };
            requestAnimationFrame(step);
        });
    }
})();
