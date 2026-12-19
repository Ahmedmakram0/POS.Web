(function () {
    'use strict';

    function initPicker(select) {
        if (select.dataset.categoryPickerReady === 'true') {
            return;
        }
        select.dataset.categoryPickerReady = 'true';

        var wrapper = document.createElement('div');
        wrapper.className = 'category-picker';

        var selectedField = document.createElement('div');
        selectedField.className = 'category-picker-selected';
        selectedField.setAttribute('aria-live', 'polite');

        var panel = document.createElement('div');
        panel.className = 'category-picker-panel';

        var toolbar = document.createElement('div');
        toolbar.className = 'category-picker-toolbar';

        var search = document.createElement('input');
        search.type = 'search';
        search.className = 'form-control form-control-sm category-picker-search';
        search.placeholder = select.dataset.searchPlaceholder || 'بحث عن فئة...';
        search.setAttribute('aria-label', 'بحث عن فئة');

        var clearBtn = document.createElement('button');
        clearBtn.type = 'button';
        clearBtn.className = 'btn btn-sm btn-outline-secondary category-picker-clear';
        clearBtn.textContent = 'مسح الكل';

        toolbar.appendChild(search);
        toolbar.appendChild(clearBtn);

        var optionsBox = document.createElement('div');
        optionsBox.className = 'category-picker-options';
        optionsBox.setAttribute('role', 'group');
        optionsBox.setAttribute('aria-label', 'الفئات المتاحة');

        var empty = document.createElement('div');
        empty.className = 'category-picker-empty d-none';
        empty.textContent = 'لا توجد فئات مطابقة.';

        panel.appendChild(toolbar);
        panel.appendChild(optionsBox);
        panel.appendChild(empty);

        wrapper.appendChild(selectedField);
        wrapper.appendChild(panel);

        select.parentNode.insertBefore(wrapper, select);
        wrapper.appendChild(select);
        select.classList.add('d-none');

        var items = Array.from(select.options).map(function (option) {
            var label = document.createElement('label');
            label.className = 'category-picker-option';

            var checkbox = document.createElement('input');
            checkbox.type = 'checkbox';
            checkbox.className = 'form-check-input';
            checkbox.value = option.value;
            checkbox.checked = option.selected;

            var text = document.createElement('span');
            text.textContent = option.textContent;

            label.appendChild(checkbox);
            label.appendChild(text);
            optionsBox.appendChild(label);

            checkbox.addEventListener('change', function () {
                option.selected = checkbox.checked;
                renderSelected();
                notifyChange();
            });

            return { option: option, checkbox: checkbox, label: label };
        });

        function selectedItems() {
            return items.filter(function (item) {
                return item.checkbox.checked;
            });
        }

        function renderSelected() {
            selectedField.innerHTML = '';
            var selected = selectedItems();

            if (selected.length === 0) {
                var placeholder = document.createElement('span');
                placeholder.className = 'category-picker-placeholder';
                placeholder.textContent = select.dataset.placeholderText || 'لم يتم اختيار فئات بعد';
                selectedField.appendChild(placeholder);
            } else {
                selected.forEach(function (item) {
                    var chip = document.createElement('span');
                    chip.className = 'category-picker-chip';

                    var chipLabel = document.createElement('span');
                    chipLabel.textContent = item.option.textContent;

                    var removeBtn = document.createElement('button');
                    removeBtn.type = 'button';
                    removeBtn.className = 'category-picker-chip-remove';
                    removeBtn.setAttribute('aria-label', 'إزالة ' + item.option.textContent);
                    removeBtn.innerHTML = '<i class="bi bi-x-lg"></i>';
                    removeBtn.addEventListener('click', function () {
                        item.checkbox.checked = false;
                        item.option.selected = false;
                        renderSelected();
                        notifyChange();
                    });

                    chip.appendChild(chipLabel);
                    chip.appendChild(removeBtn);
                    selectedField.appendChild(chip);
                });
            }

            clearBtn.disabled = selected.length === 0;
        }

        function applyFilter() {
            var query = search.value.trim().toLowerCase();
            var visible = 0;

            items.forEach(function (item) {
                var matches = !query || item.option.textContent.toLowerCase().indexOf(query) !== -1;
                item.label.classList.toggle('d-none', !matches);
                if (matches) {
                    visible++;
                }
            });

            if (visible === 0) {
                empty.textContent = items.length === 0 ? 'لا توجد فئات متاحة.' : 'لا توجد فئات مطابقة.';
                empty.classList.remove('d-none');
            } else {
                empty.classList.add('d-none');
            }
        }

        function notifyChange() {
            select.dispatchEvent(new Event('change', { bubbles: true }));
        }

        function clear(triggerChange) {
            items.forEach(function (item) {
                item.checkbox.checked = false;
                item.option.selected = false;
            });
            renderSelected();
            if (triggerChange !== false) {
                notifyChange();
            }
        }

        clearBtn.addEventListener('click', function () {
            clear(true);
        });

        search.addEventListener('input', applyFilter);

        select.categoryPicker = {
            values: function () {
                return selectedItems().map(function (item) {
                    return item.option.value;
                });
            },
            clear: function () {
                clear(true);
            },
            reset: function () {
                search.value = '';
                applyFilter();
                clear(false);
            }
        };

        renderSelected();
        applyFilter();
    }

    function initAll() {
        document.querySelectorAll('select[data-category-picker]').forEach(initPicker);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initAll);
    } else {
        initAll();
    }

    window.initCategoryPickers = initAll;
})();
