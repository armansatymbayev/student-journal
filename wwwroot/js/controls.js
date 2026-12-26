// Элементы управления по макетам Figma (Menu, DatePicker, MonthPicker, подтверждение, выбор файла).
// Системные поля остаются на странице: формы, проверка и события работают как обычно.
// На телефоне (касания) списки и календарь не подменяются — пальцем удобнее системные.
(() => {
    const MONTHS = ['Январь', 'Февраль', 'Март', 'Апрель', 'Май', 'Июнь', 'Июль', 'Август', 'Сентябрь', 'Октябрь', 'Ноябрь', 'Декабрь'];
    const SHORT = ['Янв', 'Фев', 'Мар', 'Апр', 'Май', 'Июн', 'Июл', 'Авг', 'Сен', 'Окт', 'Ноя', 'Дек'];
    const desktop = window.matchMedia('(hover: hover) and (pointer: fine)').matches;

    const el = (tag, cls, text) => {
        const node = document.createElement(tag);
        if (cls) node.className = cls;
        if (text !== undefined) node.textContent = text;
        if (tag === 'button') node.type = 'button';
        return node;
    };
    const icon = name => el('i', 'ph ph-' + name);
    const pad = n => String(n).padStart(2, '0');
    const iso = d => d.getFullYear() + '-' + pad(d.getMonth() + 1) + '-' + pad(d.getDate());
    const parse = v => { const m = /^(\d{4})-(\d{2})(?:-(\d{2}))?/.exec(v || ''); return m ? new Date(+m[1], +m[2] - 1, +(m[3] || 1)) : null; };
    const emit = input => {
        input.dispatchEvent(new Event('input', { bubbles: true }));
        input.dispatchEvent(new Event('change', { bubbles: true }));
    };

    // ---------- всплывающее окно (одно на страницу) ----------
    let pop = null;
    const close = (restore) => {
        if (!pop) return;
        const { box, anchor, focus } = pop;
        pop = null;
        box.remove();
        anchor.classList.remove('is-open');
        if (restore && focus) focus.focus({ preventScroll: true });
    };
    const place = () => {
        const { box, anchor } = pop;
        const a = anchor.getBoundingClientRect();
        const h = box.offsetHeight, w = box.offsetWidth;
        const below = a.bottom + 4;
        const top = below + h <= window.innerHeight - 8 || a.top - h - 4 < 8 ? below : a.top - h - 4;
        box.style.top = Math.max(8, Math.min(top, window.innerHeight - h - 8)) + 'px';
        box.style.left = Math.max(8, Math.min(a.left, window.innerWidth - w - 8)) + 'px';
    };
    const open = (anchor, box, focus) => {
        close(false);
        // внутри модального окна список должен лежать в нём же, иначе окажется под ним
        (anchor.closest('dialog') || document.body).appendChild(box);
        pop = { box, anchor, focus };
        anchor.classList.add('is-open');
        place();
    };

    document.addEventListener('pointerdown', e => {
        if (pop && !pop.box.contains(e.target) && !pop.anchor.contains(e.target)) close(false);
    }, true);
    window.addEventListener('resize', () => close(false));
    document.addEventListener('scroll', e => { if (pop && !pop.box.contains(e.target)) close(false); }, true);
    document.addEventListener('keydown', e => {
        if (!pop) return;
        if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); close(true); return; }
        if (e.key === 'Tab') { close(true); return; }
        const items = Array.from(pop.box.querySelectorAll('[data-nav]:not(:disabled)'));
        const step = Number(pop.box.dataset.columns || 1);
        const move = { ArrowDown: step, ArrowUp: -step, ArrowRight: step > 1 ? 1 : 0, ArrowLeft: step > 1 ? -1 : 0, Home: -items.length, End: items.length }[e.key];
        if (!move || !items.length || e.target.matches('input')) return;
        e.preventDefault();
        const at = items.indexOf(document.activeElement);
        items[Math.max(0, Math.min(items.length - 1, at < 0 ? 0 : at + move))].focus();
    }, true);

    // ---------- Menu ----------
    const menuItem = (text, selected, pick, disabled) => {
        const item = el('button', 'pop-item' + (selected ? ' selected' : ''));
        item.dataset.nav = '';
        item.setAttribute('role', 'option');
        item.setAttribute('aria-selected', selected ? 'true' : 'false');
        item.disabled = !!disabled;
        item.appendChild(el('span', null, text));
        if (selected) item.appendChild(icon('check'));
        item.addEventListener('click', e => { e.preventDefault(); pick(); });
        return item;
    };

    const openSelect = select => {
        const hidden = getComputedStyle(select).opacity === '0'; // список поверх кнопки
        const anchor = hidden ? select.parentElement : select;
        if (pop && pop.anchor === anchor) { close(true); return; }
        const box = el('div', 'pop pop-menu');
        box.setAttribute('role', 'listbox');
        let group = null;
        Array.from(select.options).forEach(option => {
            if (option.hidden) return;
            const parent = option.parentElement.tagName === 'OPTGROUP' ? option.parentElement.label : null;
            if (parent !== group) { group = parent; if (group) box.appendChild(el('div', 'pop-group', group)); }
            box.appendChild(menuItem(option.text, option.selected, () => {
                const changed = select.value !== option.value;
                close(true);
                if (changed) { select.value = option.value; emit(select); }
            }, option.disabled));
        });
        box.style.minWidth = Math.max(anchor.offsetWidth, 180) + 'px';
        open(anchor, box, select);
        const current = box.querySelector('.selected') || box.querySelector('[data-nav]');
        if (current) { current.focus({ preventScroll: true }); box.scrollTop = current.offsetTop - box.clientHeight / 2; }
    };

    if (desktop) {
        const isList = t => t instanceof HTMLSelectElement && !t.disabled && !t.multiple;
        document.addEventListener('mousedown', e => {
            if (e.button !== 0 || !isList(e.target)) return;
            e.preventDefault();
            e.target.focus({ preventScroll: true });
            openSelect(e.target);
        }, true);
        document.addEventListener('keydown', e => {
            if (pop || !isList(e.target) || !['Enter', ' ', 'ArrowDown', 'ArrowUp'].includes(e.key)) return;
            e.preventDefault();
            openSelect(e.target);
        });
    }

    // подсказки к текстовому полю (вместо системного datalist)
    if (desktop) document.querySelectorAll('input[list]').forEach(input => {
        const list = document.getElementById(input.getAttribute('list'));
        if (!list) return;
        const values = Array.from(list.querySelectorAll('option')).map(o => o.value);
        input.removeAttribute('list');
        input.setAttribute('autocomplete', 'off');
        const show = all => {
            const q = all ? '' : input.value.trim().toLowerCase();
            const found = values.filter(v => v.toLowerCase().includes(q));
            close(false);
            if (!found.length) return;
            const box = el('div', 'pop pop-menu');
            found.forEach(v => box.appendChild(menuItem(v, v === input.value, () => { input.value = v; close(true); emit(input); })));
            box.style.minWidth = input.offsetWidth + 'px';
            open(input, box, input);
        };
        input.addEventListener('click', () => show(true));
        input.addEventListener('input', e => { if (e.isTrusted) show(false); });
        input.addEventListener('keydown', e => {
            if (e.key !== 'ArrowDown') return;
            if (!pop) show(true);
            const first = pop && pop.box.querySelector('[data-nav]');
            if (first) { e.preventDefault(); e.stopPropagation(); first.focus(); }
        });
    });

    // ---------- DatePicker и MonthPicker ----------
    const arrow = (dir, label, go) => {
        const b = el('button', 'picker-arrow');
        b.setAttribute('aria-label', label);
        b.appendChild(icon('caret-' + dir));
        b.addEventListener('click', e => { e.preventDefault(); go(); });
        return b;
    };
    const cell = (cls, text, pick, disabled) => {
        const b = el('button', cls, text);
        b.dataset.nav = '';
        b.disabled = !!disabled;
        b.addEventListener('click', e => { e.preventDefault(); pick(); });
        return b;
    };
    const head = (label, onLabel, prev, next, what) => {
        const row = el('div', 'picker-head');
        const title = el('button', 'picker-title', label);
        if (onLabel) title.addEventListener('click', e => { e.preventDefault(); onLabel(); });
        else title.disabled = true;
        row.append(arrow('left', 'Предыдущий ' + what, prev), title, arrow('right', 'Следующий ' + what, next));
        return row;
    };

    // input — поле type=date или type=month; mode — что выбираем
    const openPicker = (anchor, input, focus) => {
        if (pop && pop.anchor === anchor) { close(true); return; }
        const monthOnly = input.type === 'month';
        const min = input.min || '', max = input.max || '';
        const value = parse(input.value);
        const today = new Date();
        let view = new Date((value || today).getFullYear(), (value || today).getMonth(), 1);
        let mode = monthOnly ? 'months' : 'days';
        const box = el('div', 'pop picker');
        box.setAttribute('role', 'dialog');
        box.setAttribute('aria-label', monthOnly ? 'Выбор месяца' : 'Выбор даты');

        const pick = v => { close(true); if (input.value !== v) { input.value = v; emit(input); } };
        const shift = (years, months) => { view = new Date(view.getFullYear() + years, view.getMonth() + months, 1); render(); };

        const days = () => {
            const top = el('div', 'picker-head');
            const titles = el('div', 'picker-selects');
            [[MONTHS[view.getMonth()], 'months'], [view.getFullYear(), 'years']].forEach(([text, target]) => {
                const b = el('button', 'picker-select');
                b.append(el('span', null, text), icon('caret-down'));
                b.addEventListener('click', e => { e.preventDefault(); mode = target; render(); });
                titles.appendChild(b);
            });
            const arrows = el('div', 'picker-arrows');
            arrows.append(arrow('left', 'Предыдущий месяц', () => shift(0, -1)), arrow('right', 'Следующий месяц', () => shift(0, 1)));
            top.append(titles, arrows);
            const grid = el('div', 'picker-days');
            ['Пн', 'Вт', 'Ср', 'Чт', 'Пт', 'Сб', 'Вс'].forEach(d => grid.appendChild(el('span', 'picker-weekday', d)));
            const offset = (view.getDay() + 6) % 7;
            const length = new Date(view.getFullYear(), view.getMonth() + 1, 0).getDate();
            for (let i = 0; i < Math.ceil((offset + length) / 7) * 7; i++) {
                const d = new Date(view.getFullYear(), view.getMonth(), 1 - offset + i);
                const v = iso(d);
                let cls = 'day';
                if (d.getMonth() !== view.getMonth()) cls += ' other';
                if (v === iso(today)) cls += ' today';
                if (v === input.value) cls += ' selected';
                grid.appendChild(cell(cls, d.getDate(), () => pick(v), (min && v < min) || (max && v > max)));
            }
            box.dataset.columns = 7;
            box.append(top, grid);
        };
        const months = () => {
            box.appendChild(head(view.getFullYear(), monthOnly ? null : () => { mode = 'years'; render(); },
                () => shift(-1, 0), () => shift(1, 0), 'год'));
            const grid = el('div', 'picker-months');
            SHORT.forEach((name, i) => {
                const v = view.getFullYear() + '-' + pad(i + 1);
                const selected = value && value.getFullYear() === view.getFullYear() && value.getMonth() === i;
                grid.appendChild(cell('month' + (selected ? ' selected' : ''), name, () => {
                    if (monthOnly) return pick(v);
                    view = new Date(view.getFullYear(), i, 1); mode = 'days'; render();
                }, monthOnly && ((min && v < min) || (max && v > max))));
            });
            box.dataset.columns = 3;
            box.appendChild(grid);
        };
        const years = () => {
            const start = view.getFullYear() - ((view.getFullYear() % 12 + 12) % 12);
            box.appendChild(head(start + ' – ' + (start + 11), null, () => shift(-12, 0), () => shift(12, 0), 'период'));
            const grid = el('div', 'picker-months');
            for (let y = start; y < start + 12; y++) {
                grid.appendChild(cell('month' + (value && value.getFullYear() === y ? ' selected' : ''), y, () => {
                    view = new Date(y, view.getMonth(), 1); mode = monthOnly ? 'months' : 'days'; render();
                }));
            }
            box.dataset.columns = 3;
            box.appendChild(grid);
        };
        const render = () => {
            box.textContent = '';
            ({ days, months, years })[mode]();
            if (pop && pop.box === box) {
                place();
                const target = box.querySelector('[data-nav].selected') || box.querySelector('[data-nav].today') || box.querySelector('[data-nav]:not(.other):not(:disabled)');
                if (target) target.focus({ preventScroll: true });
            }
        };
        render();
        open(anchor, box, focus);
        render();
    };

    if (desktop) {
        // поле даты: вместо системного — кнопка с календарём, само поле остаётся для отправки формы
        document.querySelectorAll('input[type="date"]').forEach(input => {
            const wrap = el('span', 'date-field');
            const trigger = el('button', 'date-trigger');
            const text = el('span');
            trigger.append(text, icon('calendar-blank'));
            input.before(wrap);
            wrap.append(trigger, input);
            input.tabIndex = -1;
            const sync = () => {
                const d = parse(input.value);
                text.textContent = d ? pad(d.getDate()) + '.' + pad(d.getMonth() + 1) + '.' + d.getFullYear() : 'дд.мм.гггг';
                trigger.classList.toggle('empty-value', !d);
                if (input.getAttribute('aria-label')) trigger.setAttribute('aria-label', input.getAttribute('aria-label') + ': ' + text.textContent);
            };
            input.addEventListener('input', sync);
            input.addEventListener('change', sync);
            if (input.form) input.form.addEventListener('reset', () => setTimeout(sync));
            trigger.addEventListener('click', e => { e.preventDefault(); openPicker(trigger, input, trigger); });
            sync();
        });

        document.querySelectorAll('.month-btn input[type="month"], .month-btn input[data-month]').forEach(input => {
            const button = input.closest('.month-btn');
            input.tabIndex = -1;
            input.style.pointerEvents = 'none';
            button.tabIndex = 0;
            button.setAttribute('role', 'button');
            button.addEventListener('click', e => { e.preventDefault(); openPicker(button, input, button); });
            button.addEventListener('keydown', e => {
                if (e.key !== 'Enter' && e.key !== ' ') return;
                e.preventDefault(); e.stopPropagation(); openPicker(button, input, button);
            });
        });
    }

    // ---------- подтверждение действия (вместо системного confirm) ----------
    document.addEventListener('submit', e => {
        const form = e.target;
        const message = form.getAttribute && form.getAttribute('data-confirm');
        if (!message || form.dataset.confirmed) return;
        e.preventDefault();
        const submitter = e.submitter;
        const dialog = el('dialog', 'dialog-box');
        const top = el('div', 'dialog-head');
        const x = el('button', 'dialog-close');
        x.setAttribute('aria-label', 'Закрыть');
        x.appendChild(icon('x'));
        top.append(el('div'), x);
        top.firstChild.appendChild(el('h2', null, 'Подтвердите действие'));
        const foot = el('div', 'dialog-foot');
        const cancel = el('button', 'btn btn-secondary', 'Отмена');
        const ok = el('button', 'btn ' + (/удал|заблок|сброс/i.test(message) ? 'btn-danger' : 'btn-primary'),
            (submitter && submitter.textContent.trim()) || 'Подтвердить');
        foot.append(cancel, ok);
        dialog.append(top, el('p', 'dialog-text', message), foot);
        document.body.appendChild(dialog);
        x.addEventListener('click', () => dialog.close());
        cancel.addEventListener('click', () => dialog.close());
        ok.addEventListener('click', () => {
            dialog.close();
            form.dataset.confirmed = '1';
            form.requestSubmit(submitter || undefined);
            delete form.dataset.confirmed;
        });
        dialog.addEventListener('close', () => dialog.remove());
        dialog.showModal();
    });

    // ---------- выбор файла ----------
    document.querySelectorAll('.dropzone').forEach(zone => {
        const input = zone.querySelector('input[type="file"]');
        const text = zone.querySelector('span');
        if (!input || !text) return;
        const initial = text.textContent;
        const sync = () => {
            const file = input.files[0];
            text.textContent = file ? file.name : initial;
            zone.classList.toggle('has-file', !!file);
            zone.classList.remove('is-invalid');
        };
        zone.tabIndex = 0;
        zone.addEventListener('keydown', e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); input.click(); } });
        input.tabIndex = -1;
        input.addEventListener('change', sync);
        input.addEventListener('invalid', () => zone.classList.add('is-invalid'));
        ['dragenter', 'dragover'].forEach(n => zone.addEventListener(n, e => { e.preventDefault(); zone.classList.add('is-drag'); }));
        ['dragleave', 'drop'].forEach(n => zone.addEventListener(n, e => { e.preventDefault(); if (!zone.contains(e.relatedTarget)) zone.classList.remove('is-drag'); }));
        zone.addEventListener('drop', e => {
            const file = e.dataTransfer.files[0];
            if (!file) return;
            if (!/\.xlsx$/i.test(file.name)) { zone.classList.add('is-invalid'); text.textContent = 'Нужен файл .xlsx'; return; }
            const data = new DataTransfer();
            data.items.add(file);
            input.files = data.files;
            sync();
        });
        if (input.form) input.form.addEventListener('reset', () => setTimeout(sync));
    });
})();

// При открытии окна фокус остаётся на самом окне, чтобы у кнопки не появлялась обводка.
// Клавишей Tab по-прежнему можно перейти к кнопкам.
(() => {
    const show = HTMLDialogElement.prototype.showModal;
    HTMLDialogElement.prototype.showModal = function () {
        show.call(this);
        const active = document.activeElement;
        if (active && active.tagName === 'BUTTON' && this.contains(active)) {
            this.tabIndex = -1;
            this.focus();
        }
    };
})();
