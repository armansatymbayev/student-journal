// Показ/скрытие пароля
document.querySelectorAll('[data-toggle-password]').forEach(btn => {
    btn.dataset.tooltip = btn.getAttribute('aria-label');
    btn.addEventListener('click', () => {
        const input = btn.closest('.input-field').querySelector('input');
        const show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        btn.querySelector('i').className = show ? 'ph ph-eye-slash' : 'ph ph-eye';
        const label = show ? 'Скрыть пароль' : 'Показать пароль';
        btn.setAttribute('aria-label', label);
        btn.dataset.tooltip = label;
    });
});

// Состояние загрузки кнопки при отправке формы
document.querySelectorAll('form[data-loading]').forEach(form => {
    form.addEventListener('submit', () => {
        const btn = form.querySelector('button[type=submit]');
        if (!btn) return;
        btn.classList.add('is-loading');
        const text = btn.dataset.loadingText;
        if (text) btn.innerHTML = '<i class="ph ph-circle-notch spin"></i>' + text;
    });
});

// Проверка правил пароля «на лету»
const pwd = document.querySelector('[data-password-rules]');
if (pwd) {
    const rules = {
        length: v => v.length >= 8,
        digit: v => /\d/.test(v),
        upper: v => /[A-ZА-ЯЁ]/.test(v),
        lower: v => /[a-zа-яё]/.test(v)
    };
    const update = () => {
        document.querySelectorAll('.rule[data-rule]').forEach(el => {
            const ok = rules[el.dataset.rule](pwd.value);
            el.classList.toggle('ok', ok);
            el.querySelector('i').className = ok ? 'ph-fill ph-check-circle' : 'ph ph-circle';
        });
    };
    pwd.addEventListener('input', update);
    update();
}

// Таймер «Отправить снова через 0:59»
document.querySelectorAll('[data-resend]').forEach(box => {
    const timer = box.querySelector('[data-resend-timer]');
    const action = box.querySelector('[data-resend-action]');
    let left = parseInt(box.dataset.resend, 10) || 60;
    const fmt = s => `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
    const tick = () => {
        if (left <= 0) { timer.hidden = true; action.hidden = false; return; }
        timer.textContent = `Отправить снова через ${fmt(left)}`;
        left--; setTimeout(tick, 1000);
    };
    timer.hidden = false; action.hidden = true; tick();
});
