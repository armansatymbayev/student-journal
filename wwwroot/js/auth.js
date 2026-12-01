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

// Состояние загрузки при отправке формы (Figma: Login · Loading, Password recovery · Loading):
// кнопка показывает спиннер, поля и кнопка Google становятся неактивными.
// Поля делаем readonly, а не disabled, — иначе браузер не отправит их значения.
document.querySelectorAll('form[data-loading]').forEach(form => {
    form.addEventListener('submit', e => {
        if (e.defaultPrevented) return; // форма не прошла проверку на странице
        const btn = form.querySelector('button[type=submit]');
        if (btn) {
            btn.classList.add('is-loading');
            const text = btn.dataset.loadingText;
            if (text) btn.innerHTML = '<i class="ph ph-circle-notch spin"></i>' + text;
        }
        form.querySelectorAll('.input').forEach(box => {
            box.classList.add('is-disabled');
            box.querySelectorAll('input').forEach(i => i.readOnly = true);
        });
        document.querySelectorAll('[data-external-login] button').forEach(b => b.disabled = true);
    });
});

// После «Назад» браузер может показать страницу из кэша в состоянии загрузки — перезагружаем
window.addEventListener('pageshow', e => { if (e.persisted) location.reload(); });

// Учётная запись заблокирована (Figma: Login · Account blocked): «Войти» неактивна,
// пока пользователь не изменит логин
document.querySelectorAll('[data-blocked-submit]').forEach(btn => {
    const login = btn.form.querySelector('input[name="Login"]');
    if (!login) return;
    const initial = login.value;
    login.addEventListener('input', () => { btn.disabled = login.value === initial; });
});

// Правила пароля (Figma: New password, … · Weak password, … · Passwords don't match)
// По мере ввода выполненные правила становятся зелёными галочками.
// При попытке сохранить невыполненные правила подсвечиваются красными крестиками.
const pwd = document.querySelector('[data-password-rules]');
if (pwd) {
    const rules = {
        length: v => v.length >= 8,
        digit: v => /\d/.test(v),
        upper: v => /[A-ZА-ЯЁ]/.test(v),
        lower: v => /[a-zа-яё]/.test(v)
    };
    let tried = false; // пользователь уже нажимал «Сохранить пароль»
    const ruleEls = document.querySelectorAll('.rule[data-rule]');
    const update = () => {
        let allOk = true;
        ruleEls.forEach(el => {
            const ok = rules[el.dataset.rule](pwd.value);
            const fail = !ok && tried;
            allOk = allOk && ok;
            el.classList.toggle('ok', ok);
            el.classList.toggle('fail', fail);
            el.querySelector('i').className =
                ok ? 'ph-fill ph-check-circle' : fail ? 'ph-fill ph-x-circle' : 'ph ph-circle';
        });
        return allOk;
    };
    pwd.addEventListener('input', update);
    update();

    const confirm = document.querySelector('[data-password-confirm]');
    const setError = (input, message) => {
        const box = input.closest('.input');
        box.querySelector('.input-field').classList.toggle('is-invalid', !!message);
        const err = box.querySelector('.input-error');
        if (err) err.textContent = message;
    };
    if (confirm) confirm.addEventListener('input', () => setError(confirm, ''));

    pwd.form.addEventListener('submit', e => {
        tried = true;
        const strong = update();
        const match = !confirm || confirm.value === pwd.value;
        if (strong && match) return;
        e.preventDefault();
        if (!strong) pwd.focus();
        else { setError(confirm, 'Пароли не совпадают'); confirm.focus(); }
    }, { capture: true }); // раньше обработчика загрузки, чтобы не включить спиннер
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
