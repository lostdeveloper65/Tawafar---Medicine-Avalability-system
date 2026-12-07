(() => {
    const STORAGE_KEY = 'tawafar-theme';

    const getStoredTheme = () => {
        try {
            const value = localStorage.getItem(STORAGE_KEY);
            return value === 'dark' || value === 'light' ? value : null;
        } catch {
            return null;
        }
    };

    const saveTheme = (theme) => {
        try {
            localStorage.setItem(STORAGE_KEY, theme);
        } catch {
            // Ignore storage errors in restricted browsing contexts.
        }
    };

    const getPreferredTheme = () => {
        const stored = getStoredTheme();
        if (stored) {
            return stored;
        }
        return window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches
            ? 'dark'
            : 'light';
    };

    const getActiveTheme = () => {
        const current = document.documentElement.getAttribute('data-bs-theme');
        return current === 'dark' || current === 'light' ? current : getPreferredTheme();
    };

    const syncToggleUi = (theme) => {
        const toggleBtn = document.getElementById('tawafarThemeToggle');
        const iconEl = document.getElementById('tawafarThemeIcon');
        const labelEl = document.getElementById('tawafarThemeLabel');
        if (!toggleBtn) {
            return;
        }

        const isDark = theme === 'dark';
        const nextLabel = isDark ? 'Switch to Light Mode' : 'Switch to Dark Mode';

        toggleBtn.setAttribute('aria-label', nextLabel);
        toggleBtn.setAttribute('aria-pressed', isDark ? 'true' : 'false');
        toggleBtn.setAttribute('data-bs-title', nextLabel);
        toggleBtn.removeAttribute('title');

        if (iconEl) {
            iconEl.className = isDark ? 'bi bi-sun-fill' : 'bi bi-moon-stars-fill';
        }
        if (labelEl) {
            labelEl.textContent = nextLabel;
        }

        if (typeof bootstrap !== 'undefined' && bootstrap.Tooltip) {
            const tooltip = bootstrap.Tooltip.getOrCreateInstance(toggleBtn);
            if (tooltip && typeof tooltip.setContent === 'function') {
                tooltip.setContent({ '.tooltip-inner': nextLabel });
            }
        }
    };

    const applyTheme = (theme, animate) => {
        if (animate) {
            document.documentElement.classList.add('tawafar-theme-transitioning');
            window.setTimeout(() => {
                document.documentElement.classList.remove('tawafar-theme-transitioning');
            }, 260);
        }

        document.documentElement.setAttribute('data-bs-theme', theme);
        syncToggleUi(theme);
        window.dispatchEvent(new CustomEvent('tawafar:themechange', { detail: { theme } }));
    };

    document.addEventListener('DOMContentLoaded', () => {
        if (typeof bootstrap !== 'undefined' && bootstrap.Tooltip) {
            document.querySelectorAll('[data-bs-toggle="tooltip"]').forEach((el) => {
                bootstrap.Tooltip.getOrCreateInstance(el);
            });
        }

        syncToggleUi(getActiveTheme());

        const toggleBtn = document.getElementById('tawafarThemeToggle');
        if (toggleBtn) {
            toggleBtn.addEventListener('click', () => {
                const nextTheme = getActiveTheme() === 'dark' ? 'light' : 'dark';
                saveTheme(nextTheme);
                applyTheme(nextTheme, true);

                if (typeof bootstrap !== 'undefined' && bootstrap.Tooltip) {
                    const tooltip = bootstrap.Tooltip.getInstance(toggleBtn);
                    tooltip?.hide();
                }
            });
        }

        if (window.matchMedia) {
            const mediaQuery = window.matchMedia('(prefers-color-scheme: dark)');
            const handleSystemChange = (event) => {
                if (!getStoredTheme()) {
                    applyTheme(event.matches ? 'dark' : 'light', true);
                }
            };
            if (typeof mediaQuery.addEventListener === 'function') {
                mediaQuery.addEventListener('change', handleSystemChange);
            }
        }
    });
})();
