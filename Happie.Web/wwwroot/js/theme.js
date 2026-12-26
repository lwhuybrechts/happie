// Applies the Effective_Theme to the document: data-theme, data-bs-theme and the theme-color meta tag.
// Loaded synchronously in <head> so the theme is set before first paint and before Blazor starts.
(function () {
    'use strict';
    window.happie = window.happie || {};

    const STORAGE_KEY = 'theme';
    const DARK_QUERY = '(prefers-color-scheme: dark)';
    const FALLBACK_BACKGROUND = { light: '#ffffff', dark: '#121212' };

    // Normalizes a stored or supplied value. Anything unknown yields 'system'.
    function normalize(value) {
        return value === 'light' || value === 'dark' ? value : 'system';
    }

    // Reads the stored preference. Storage failures yield 'system'.
    function readStoredPreference() {
        try {
            return normalize(window.localStorage.getItem(STORAGE_KEY));
        } catch (error) {
            return 'system';
        }
    }

    // Returns true when the device prefers a dark color scheme. Missing matchMedia counts as light.
    function deviceIsDark() {
        try {
            return typeof window.matchMedia === 'function' && window.matchMedia(DARK_QUERY).matches;
        } catch (error) {
            return false;
        }
    }

    // Resolves a preference to 'light' or 'dark'.
    function resolve(preference) {
        if (preference === 'light' || preference === 'dark')
            return preference;
        return deviceIsDark() ? 'dark' : 'light';
    }

    // Returns the theme-color meta tag, creating it when it is missing.
    function getThemeColorMeta() {
        let meta = document.querySelector('meta[name="theme-color"]');
        if (!meta) {
            meta = document.createElement('meta');
            meta.setAttribute('name', 'theme-color');
            document.head.appendChild(meta);
        }
        return meta;
    }

    // Reads the --color-bg token, falling back to a fixed color while theme.css is not available.
    function readBackgroundColor(theme) {
        let color = '';
        try {
            color = window.getComputedStyle(document.documentElement).getPropertyValue('--color-bg').trim();
        } catch (error) {
            color = '';
        }
        return color || FALLBACK_BACKGROUND[theme];
    }

    // Applies the given preference, or the stored preference when none is given.
    function apply(preference) {
        const normalized = preference === undefined || preference === null
            ? readStoredPreference()
            : normalize(preference);
        const theme = resolve(normalized);
        const root = document.documentElement;
        root.setAttribute('data-theme', theme);
        root.setAttribute('data-bs-theme', theme);
        getThemeColorMeta().setAttribute('content', readBackgroundColor(theme));
    }

    // Re-applies the theme on device scheme changes, only while the stored preference is 'system'.
    function watchSystem() {
        if (typeof window.matchMedia !== 'function')
            return;
        const query = window.matchMedia(DARK_QUERY);
        const onChange = function () {
            if (readStoredPreference() === 'system')
                apply('system');
        };
        if (typeof query.addEventListener === 'function')
            query.addEventListener('change', onChange);
        else if (typeof query.addListener === 'function')
            query.addListener(onChange);
    }

    window.happie.theme = {
        apply: apply,
        watchSystem: watchSystem
    };

    // Startup: apply the stored preference and register the system listener once.
    apply();
    watchSystem();
})();
