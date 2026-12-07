(() => {
    function setFieldValue(selector, value) {
        if (!selector) return;
        const el = document.querySelector(selector);
        if (!el || value === undefined || value === null) return;
        el.value = value;
        el.dispatchEvent(new Event('change', { bubbles: true }));
    }

    function matchCategoryOption(selectSelector, suggestedCategory) {
        if (!selectSelector || !suggestedCategory) return false;
        const selectEl = document.querySelector(selectSelector);
        if (!selectEl) return false;

        const target = suggestedCategory.trim().toLowerCase();
        for (const option of selectEl.options) {
            const text = (option.textContent || '').trim().toLowerCase();
            if (text === target || text.startsWith(target + ' (') || text.includes(target)) {
                selectEl.value = option.value;
                selectEl.dispatchEvent(new Event('change', { bubbles: true }));
                return true;
            }
        }
        return false;
    }

    function mapRegulatoryEnumValue(suggestedRegulatoryClass) {
        switch ((suggestedRegulatoryClass || '').toLowerCase()) {
            case 'otc':
                return '0';
            case 'prescriptiononly':
                return '1';
            case 'controlled':
                return '2';
            default:
                return null;
        }
    }

    function createBadge(text, className) {
        const badge = document.createElement('span');
        badge.className = className;
        badge.textContent = text;
        return badge;
    }

    window.TawafarOpenFda = {
        attach(config) {
            const root = document.querySelector(config.rootSelector);
            if (!root) return;

            const endpoint = root.dataset.endpoint;
            const queryInput = root.querySelector('.js-openfda-query');
            const searchBtn = root.querySelector('.js-openfda-search-btn');
            const btnLabel = root.querySelector('.js-openfda-btn-label');
            const spinner = root.querySelector('.js-openfda-spinner');
            const statusBox = root.querySelector('.js-openfda-status');
            const resultsBox = root.querySelector('.js-openfda-results');

            if (!endpoint || !queryInput || !searchBtn || !statusBox || !resultsBox) return;

            let activeController = null;

            const setStatus = (message, tone) => {
                if (!message) {
                    statusBox.classList.add('d-none');
                    statusBox.textContent = '';
                    return;
                }

                const toneClass = tone === 'error'
                    ? 'alert alert-warning py-2 px-3 mb-0'
                    : tone === 'success'
                        ? 'text-teal fw-medium'
                        : 'text-body-secondary';

                statusBox.className = `small mt-2 js-openfda-status ${toneClass}`;
                statusBox.textContent = message;
            };

            const setLoading = (isLoading) => {
                searchBtn.disabled = isLoading;
                if (btnLabel) btnLabel.classList.toggle('d-none', isLoading);
                if (spinner) spinner.classList.toggle('d-none', !isLoading);
            };

            const applyMatch = (match, selectedBtn) => {
                resultsBox.querySelectorAll('.tawafar-openfda-result').forEach((btn) => {
                    btn.classList.remove('is-selected');
                });
                selectedBtn.classList.add('is-selected');

                setFieldValue(config.fields.nameEn, match.brandName || '');
                setFieldValue(config.fields.genericName, match.genericName || '');
                setFieldValue(config.fields.strength, match.strength || '');
                setFieldValue(config.fields.dosageForm, match.dosageForm || '');

                if (config.fields.packageSize && match.packageSizeHint) {
                    const packEl = document.querySelector(config.fields.packageSize);
                    if (packEl && !packEl.value.trim()) {
                        setFieldValue(config.fields.packageSize, match.packageSizeHint);
                    } else if (packEl && config.overwritePackageSize) {
                        setFieldValue(config.fields.packageSize, match.packageSizeHint);
                    }
                }

                const categoryMatched = matchCategoryOption(
                    config.fields.categorySelect,
                    match.suggestedCategory);

                if (config.applyRegulatoryHint && config.fields.rxSelect && match.suggestedRegulatoryClass) {
                    const rxVal = mapRegulatoryEnumValue(match.suggestedRegulatoryClass);
                    if (rxVal !== null) {
                        setFieldValue(config.fields.rxSelect, rxVal);
                    }
                }

                const hintParts = [];
                hintParts.push(`Imported "${match.brandName}" (${match.genericName}).`);
                if (match.categoryHint) {
                    hintParts.push(
                        categoryMatched
                            ? `Category matched: ${match.suggestedCategory}.`
                            : `Category hint: ${match.categoryHint}.`);
                }
                if (match.deaSchedule) {
                    hintParts.push(`US FDA DEA Schedule ${match.deaSchedule} — verify Controlled status!`);
                }
                if (config.postImportHint) {
                    hintParts.push(config.postImportHint);
                }

                setStatus(hintParts.join(' '), match.deaSchedule ? 'error' : 'success');

                if (config.fields.focusAfterImport) {
                    const focusEl = document.querySelector(config.fields.focusAfterImport);
                    if (focusEl && !focusEl.value.trim()) {
                        focusEl.focus();
                    }
                }
            };

            const renderMatches = (matches) => {
                resultsBox.replaceChildren();
                if (!Array.isArray(matches) || matches.length === 0) {
                    resultsBox.classList.add('d-none');
                    return;
                }

                matches.forEach((match) => {
                    const itemBtn = document.createElement('button');
                    itemBtn.type = 'button';
                    itemBtn.className = 'tawafar-openfda-result';
                    itemBtn.setAttribute('role', 'option');

                    const topRow = document.createElement('div');
                    topRow.className = 'd-flex flex-wrap justify-content-between align-items-start gap-2';

                    const titleWrap = document.createElement('div');
                    const title = document.createElement('div');
                    title.className = 'fw-semibold';
                    title.textContent = match.brandName || match.genericName || 'Unknown Drug';

                    const subtitle = document.createElement('div');
                    subtitle.className = 'small text-body-secondary';
                    const metaParts = [match.genericName, match.strength, match.dosageForm]
                        .filter((part) => typeof part === 'string' && part.trim().length > 0);
                    subtitle.textContent = metaParts.join(' • ');

                    titleWrap.appendChild(title);
                    titleWrap.appendChild(subtitle);

                    const badgeGroup = document.createElement('div');
                    badgeGroup.className = 'd-flex flex-wrap align-items-center gap-1';
                    if (match.categoryHint) {
                        badgeGroup.appendChild(
                            createBadge(
                                match.categoryHint,
                                'badge rounded-pill bg-teal-subtle text-teal'));
                    }
                    if (match.deaSchedule) {
                        badgeGroup.appendChild(
                            createBadge(
                                `DEA ${match.deaSchedule}`,
                                'badge rounded-pill bg-danger-subtle text-danger-emphasis border border-danger-subtle'));
                    }
                    badgeGroup.appendChild(
                        createBadge(
                            'Autofill',
                            'badge rounded-pill bg-body-tertiary text-body border'));

                    topRow.appendChild(titleWrap);
                    topRow.appendChild(badgeGroup);
                    itemBtn.appendChild(topRow);

                    itemBtn.addEventListener('click', () => applyMatch(match, itemBtn));
                    resultsBox.appendChild(itemBtn);
                });

                resultsBox.classList.remove('d-none');
            };

            const runSearch = async () => {
                const query = (queryInput.value || '').trim();
                if (query.length < 2) {
                    renderMatches([]);
                    setStatus('Enter at least 2 characters (brand or generic name) to search OpenFDA.', 'info');
                    return;
                }

                if (activeController) {
                    activeController.abort();
                }
                activeController = new AbortController();

                setLoading(true);
                setStatus('Searching OpenFDA drug directory...', 'info');
                renderMatches([]);

                try {
                    const url = `${endpoint}?query=${encodeURIComponent(query)}`;
                    const response = await fetch(url, {
                        method: 'GET',
                        headers: { 'Accept': 'application/json' },
                        signal: activeController.signal
                    });

                    const contentType = response.headers.get('content-type') || '';
                    if (!response.ok || !contentType.includes('application/json')) {
                        setStatus(
                            'Could not complete OpenFDA lookup right now. You can still enter the medicine details manually.',
                            'error');
                        return;
                    }

                    const data = await response.json();
                    const matches = Array.isArray(data.matches) ? data.matches : [];
                    renderMatches(matches);

                    if (matches.length > 0) {
                        setStatus(
                            data.message || `Found ${matches.length} match(es). Click a match to autofill.`,
                            'success');
                    } else {
                        setStatus(
                            data.message || 'No matching drugs found in OpenFDA. Enter details manually.',
                            data.succeeded === false ? 'error' : 'info');
                    }
                } catch (err) {
                    if (err && err.name === 'AbortError') {
                        return;
                    }
                    setStatus(
                        'Unable to reach the server for OpenFDA lookup. You can still enter the medicine details manually.',
                        'error');
                } finally {
                    setLoading(false);
                }
            };

            searchBtn.addEventListener('click', runSearch);

            queryInput.addEventListener('keydown', (event) => {
                if (event.key === 'Enter') {
                    event.preventDefault();
                    event.stopPropagation();
                    runSearch();
                }
            });
        }
    };
})();
