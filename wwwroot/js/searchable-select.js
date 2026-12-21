(function () {
    'use strict';

    function initSelect(select) {
        if (select.dataset.searchableSelectReady === 'true') {
            return;
        }
        select.dataset.searchableSelectReady = 'true';

        var wrapper = document.createElement('div');
        wrapper.className = 'searchable-select position-relative';

        var input = document.createElement('input');
        input.type = 'text';
        input.className = 'form-control searchable-select-input';
        input.autocomplete = 'off';
        input.setAttribute('role', 'combobox');
        input.setAttribute('aria-expanded', 'false');
        input.placeholder = select.dataset.placeholderText || 'اختر...';

        var list = document.createElement('div');
        list.className = 'searchable-select-list d-none';

        select.parentNode.insertBefore(wrapper, select);
        wrapper.appendChild(input);
        wrapper.appendChild(list);
        wrapper.appendChild(select);
        select.classList.add('d-none');

        var isOpen = false;

        function selectedOption() {
            return Array.from(select.options).find(function (o) {
                return o.value !== '' && o.value === select.value;
            }) || null;
        }

        function syncInput() {
            var option = selectedOption();
            input.value = option ? option.textContent : '';
        }

        function close() {
            isOpen = false;
            list.classList.add('d-none');
            input.setAttribute('aria-expanded', 'false');
            syncInput();
        }

        function render(filterText) {
            list.innerHTML = '';
            var term = (filterText || '').trim().toLowerCase();
            var options = Array.from(select.options).filter(function (option) {
                return option.value !== '' && (!term || option.textContent.toLowerCase().indexOf(term) !== -1);
            });

            if (options.length === 0) {
                var empty = document.createElement('div');
                empty.className = 'searchable-select-empty';
                empty.textContent = 'لا توجد نتائج';
                list.appendChild(empty);
                return;
            }

            options.forEach(function (option) {
                var item = document.createElement('button');
                item.type = 'button';
                item.className = 'searchable-select-option' + (option.value === select.value ? ' active' : '');
                item.textContent = option.textContent;
                item.addEventListener('mousedown', function (e) {
                    e.preventDefault();
                    select.value = option.value;
                    syncInput();
                    select.dispatchEvent(new Event('change', { bubbles: true }));
                    close();
                });
                list.appendChild(item);
            });
        }

        function open(filterText) {
            isOpen = true;
            list.classList.remove('d-none');
            input.setAttribute('aria-expanded', 'true');
            render(filterText);
        }

        input.addEventListener('focus', function () {
            open('');
            input.select();
        });

        input.addEventListener('click', function () {
            if (!isOpen) {
                open('');
            }
        });

        input.addEventListener('input', function () {
            if (!isOpen) {
                isOpen = true;
                list.classList.remove('d-none');
                input.setAttribute('aria-expanded', 'true');
            }
            render(input.value);
        });

        input.addEventListener('keydown', function (e) {
            if (e.key === 'Escape') {
                close();
                input.blur();
            } else if (e.key === 'Enter') {
                var first = list.querySelector('.searchable-select-option');
                if (isOpen && first) {
                    e.preventDefault();
                    first.dispatchEvent(new Event('mousedown'));
                }
            }
        });

        document.addEventListener('click', function (e) {
            if (!wrapper.contains(e.target)) {
                close();
            }
        });

        select.addEventListener('change', function () {
            if (!isOpen) {
                syncInput();
            } else if (document.activeElement !== input) {
                syncInput();
            }
        });

        syncInput();
    }

    function initAll() {
        document.querySelectorAll('select[data-searchable-select]').forEach(initSelect);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initAll);
    } else {
        initAll();
    }

    window.initSearchableSelects = initAll;
})();
