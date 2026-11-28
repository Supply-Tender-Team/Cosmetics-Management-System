(() => {
    // Use the same searchable menu for every filter, keeping the select as the submitted field.
    const selects = document.querySelectorAll('.compare-offers-page .compare-filter-panel select');

    for (const select of selects) {
        const label = select.labels[0];
        if (!label || select.options.length === 0) continue;

        const picker = document.createElement('div');
        picker.className = 'compare-tender-picker compare-select-picker';
        picker.dataset.tenderPicker = '';
        picker.innerHTML = `
            <button type="button" class="form-select compare-tender-trigger" data-tender-trigger
                    aria-haspopup="listbox" aria-expanded="false">
                <span data-tender-current></span>
                <i class="bi bi-chevron-down" aria-hidden="true"></i>
            </button>
            <div class="compare-tender-menu" data-tender-menu hidden>
                <div class="compare-tender-search-wrap">
                    <i class="bi bi-search" aria-hidden="true"></i>
                    <input type="search" class="compare-tender-search" autocomplete="off" data-tender-search />
                </div>
                <div class="compare-tender-options" role="listbox" data-tender-options></div>
                <p class="compare-tender-no-results" role="status" data-tender-empty hidden>No matching options.</p>
            </div>`;

        const trigger = picker.querySelector('[data-tender-trigger]');
        const current = picker.querySelector('[data-tender-current]');
        const search = picker.querySelector('[data-tender-search]');
        const list = picker.querySelector('[data-tender-options]');
        const labelText = label.textContent.trim();

        trigger.id = select.id + '-picker';
        label.id = select.id + '-label';
        label.htmlFor = trigger.id;
        current.id = select.id + '-current';
        current.textContent = select.selectedOptions[0]?.label ?? '';
        list.id = select.id + '-options';
        trigger.setAttribute('aria-controls', list.id);
        trigger.setAttribute('aria-labelledby', label.id + ' ' + current.id);
        list.setAttribute('aria-labelledby', label.id);
        search.setAttribute('aria-label', 'Search ' + labelText.toLowerCase());
        search.placeholder = 'Search ' + labelText.toLowerCase() + '…';

        for (const option of select.options) {
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'compare-tender-option';
            button.tabIndex = -1;
            button.setAttribute('role', 'option');
            button.setAttribute('aria-selected', String(option.selected));
            button.classList.toggle('is-selected', option.selected);
            button.dataset.tenderOption = '';
            button.dataset.value = option.value;
            button.dataset.search = option.label;
            const name = document.createElement('span');
            name.className = 'compare-tender-option-main';
            const text = document.createElement('span');
            text.textContent = option.label;
            name.append(text);
            button.append(name);
            list.append(button);
        }

        select.after(picker);
        picker.append(select);
        select.hidden = true;
    }

    const pickers = document.querySelectorAll('[data-tender-picker]');

    for (const picker of pickers) {
        const form = picker.closest('form');
        const trigger = picker.querySelector('[data-tender-trigger]');
        const current = picker.querySelector('[data-tender-current]');
        const select = picker.querySelector('select');
        const value = select ?? picker.querySelector('[data-tender-value]');
        const menu = picker.querySelector('[data-tender-menu]');
        const search = picker.querySelector('[data-tender-search]');
        const list = picker.querySelector('[data-tender-options]');
        const empty = picker.querySelector('[data-tender-empty]');
        const options = Array.from(picker.querySelectorAll('[data-tender-option]'));

        if (!form || !trigger || !current || !value || !menu || !search || !list) continue;

        function getVisibleOptions() {
            return options.filter(option => !option.hidden);
        }

        function updateOptions(query = '') {
            const term = query.trim().toLocaleLowerCase();
            for (const option of options) {
                option.hidden = !option.dataset.search.toLocaleLowerCase().includes(term);
            }
            if (empty) empty.hidden = getVisibleOptions().length > 0;
        }

        function positionMenu() {
            const rect = trigger.getBoundingClientRect();
            const edgeGap = 12;
            const menuGap = 8;
            const below = Math.max(0, window.innerHeight - rect.bottom - edgeGap);
            const headerBottom = document.querySelector('.dash-header')?.getBoundingClientRect().bottom ?? 0;
            const above = Math.max(0, rect.top - Math.max(0, headerBottom) - edgeGap);
            const opensUp = below < 220 && above > below;
            const available = opensUp ? above : below;
            menu.classList.toggle('is-open-up', opensUp);
            // Cap the popup to the exact space on its chosen side so it never escapes the viewport.
            menu.style.maxHeight = `${Math.max(0, Math.min(420, available - menuGap))}px`;
        }

        function openMenu() {
            menu.hidden = false;
            picker.classList.add('is-open');
            trigger.setAttribute('aria-expanded', 'true');
            search.value = '';
            updateOptions();
            positionMenu();
            search.focus({ preventScroll: true });
        }

        function closeMenu(returnFocus = false) {
            menu.hidden = true;
            menu.classList.remove('is-open-up');
            picker.classList.remove('is-open');
            trigger.setAttribute('aria-expanded', 'false');
            menu.style.maxHeight = '';
            if (returnFocus) trigger.focus({ preventScroll: true });
        }

        function selectOption(option) {
            value.value = option.dataset.value;
            search.setCustomValidity('');
            for (const item of options) {
                const isSelected = item === option;
                item.classList.toggle('is-selected', isSelected);
                item.setAttribute('aria-selected', String(isSelected));
            }

            if (select) {
                current.textContent = select.selectedOptions[0]?.label ?? '';
                select.dispatchEvent(new Event('change', { bubbles: true }));
                closeMenu(true);
                return;
            }

            const title = document.createElement('span');
            title.className = 'compare-tender-current-title';
            title.textContent = option.querySelector('.compare-tender-option-main > span')?.textContent ?? '';
            const meta = document.createElement('small');
            meta.textContent = [...option.querySelectorAll('.compare-tender-option-meta small')]
                .map(item => item.textContent.trim()).join(' · ');
            current.replaceChildren(title, meta);
            closeMenu(true);
        }

        trigger.addEventListener('click', () => menu.hidden ? openMenu() : closeMenu());
        trigger.addEventListener('keydown', event => {
            if (event.key === 'ArrowDown' || event.key === 'Enter' || event.key === ' ') {
                event.preventDefault();
                if (menu.hidden) openMenu();
            }
        });

        search.addEventListener('input', () => updateOptions(search.value));
        search.addEventListener('keydown', event => {
            const shown = getVisibleOptions();
            if (event.key === 'Enter') {
                event.preventDefault();
                if (shown.length) selectOption(shown[0]);
            } else if (event.key === 'ArrowDown' && shown.length) {
                event.preventDefault();
                shown[0].focus();
            } else if (event.key === 'ArrowUp' && shown.length) {
                event.preventDefault();
                shown[shown.length - 1].focus();
            } else if (event.key === 'Escape') {
                event.preventDefault();
                closeMenu(true);
            }
        });

        for (const option of options) {
            option.addEventListener('click', () => selectOption(option));
        }

        list.addEventListener('keydown', event => {
            const shown = getVisibleOptions();
            const index = shown.indexOf(document.activeElement);
            if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
                event.preventDefault();
                const step = event.key === 'ArrowDown' ? 1 : -1;
                shown[(index + step + shown.length) % shown.length]?.focus();
            } else if (event.key === 'Home' && shown.length) {
                event.preventDefault();
                shown[0].focus();
            } else if (event.key === 'End' && shown.length) {
                event.preventDefault();
                shown[shown.length - 1].focus();
            } else if (event.key === 'Escape') {
                event.preventDefault();
                closeMenu(true);
            }
        });

        document.addEventListener('pointerdown', event => {
            if (!picker.contains(event.target)) closeMenu();
        });
        window.addEventListener('resize', () => {
            if (!menu.hidden) positionMenu();
        });
        window.addEventListener('scroll', () => {
            if (!menu.hidden) positionMenu();
        }, true);

        picker.addEventListener('focusout', event => {
            if (event.relatedTarget && !picker.contains(event.relatedTarget)) closeMenu();
        });

        if (select) continue;
        form.addEventListener('submit', event => {
            if (value.value) return;
            event.preventDefault();
            openMenu();
            search.setCustomValidity('Choose a tender before loading the comparison.');
            search.reportValidity();
            search.addEventListener('input', () => search.setCustomValidity(''), { once: true });
        });
    }
})();
