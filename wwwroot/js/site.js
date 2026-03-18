/* @ts-nocheck */
/* global toggleSidebarGroup for inline onclick fallback */
function toggleSidebarGroup(id) {
    try {
        console.debug('toggleSidebarGroup called for', id);
        var el = document.getElementById(id);
        if (!el) { console.debug('toggleSidebarGroup: element not found', id); return; }
        var group = el.closest('.sidebar-group');
        if (!group) { console.debug('toggleSidebarGroup: group not found for', id); return; }
        group.classList.toggle('open');
        var btn = group.querySelector('.sidebar-item.has-arrow');
        if (btn) btn.setAttribute('aria-expanded', group.classList.contains('open'));
        console.debug('toggleSidebarGroup: new state open=', group.classList.contains('open'));
    } catch (e) { console.error(e); }
}

// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

// Centralized UI scripts moved from layout
(function () {
    function qs(selector) { return document.querySelector(selector); }
    function qsa(selector) { return Array.from(document.querySelectorAll(selector)); }

    // Theme selection (light | dark | system)
    const THEME_KEY = 'app_theme';
    function getSystemTheme() {
        return (window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches) ? 'dark' : 'light';
    }

    function applyTheme(mode) {
        const m = mode || localStorage.getItem(THEME_KEY) || 'system';
        const effective = (m === 'system') ? getSystemTheme() : m;
        // Keep both attributes so our custom CSS and Bootstrap's theme system stay in sync
        document.documentElement.setAttribute('data-theme', effective);
        document.documentElement.setAttribute('data-bs-theme', effective);
    }

    function setTheme(mode) {
        localStorage.setItem(THEME_KEY, mode);
        applyTheme(mode);
        updateThemeMenu(mode);
    }

    function updateThemeMenu(mode) {
        const selected = mode || localStorage.getItem(THEME_KEY) || 'system';
        qsa('[data-theme-choice]').forEach(btn => {
            const isActive = (btn.getAttribute('data-theme-choice') === selected);
            btn.classList.toggle('active', isActive);
            btn.setAttribute('aria-pressed', isActive ? 'true' : 'false');
        });
    }

    // apply theme as early as possible
    applyTheme(localStorage.getItem(THEME_KEY) || 'system');

    // keep in sync with system theme changes when in system mode
    try {
        const mq = window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)');
        if (mq) {
            mq.addEventListener('change', () => {
                if ((localStorage.getItem(THEME_KEY) || 'system') === 'system') applyTheme('system');
            });
        }
    } catch { /* ignore */ }

    // Delegated click handler so toggles work even if individual handlers fail to attach
    document.addEventListener('click', function (e) {
        try {
            const btn = e.target.closest && e.target.closest('.sidebar-item.has-arrow');
            if (btn && document.body.contains(btn)) {
                console.debug('delegated click on sidebar-item.has-arrow', btn);
                const group = btn.closest('.sidebar-group');
                if (!group) { console.debug('delegated: no group found'); return; }
                group.classList.toggle('open');
                btn.setAttribute('aria-expanded', group.classList.contains('open'));
                // position sublist so it aligns with the toggle and fits in viewport
                if (group.classList.contains('open')) positionSidebarSublist(btn);
                e.preventDefault();
            }
        } catch (ex) { console.error(ex); }
    }, false);

    // keyboard activation for accessibility (Enter/Space)
    document.addEventListener('keydown', function (e) {
        const active = document.activeElement;
        if (!active) return;
        if (active.classList && active.classList.contains('sidebar-item') && active.classList.contains('has-arrow')) {
            if (e.key === 'Enter' || e.key === ' ') {
                e.preventDefault();
                const group = active.closest('.sidebar-group');
                if (!group) return;
                const isOpen = group.classList.toggle('open');
                active.setAttribute('aria-expanded', isOpen);
            }
        }
    });

    document.addEventListener('DOMContentLoaded', function () {
        updateThemeMenu(localStorage.getItem(THEME_KEY) || 'system');

        // Theme menu click
        document.addEventListener('click', function (e) {
            const themeToggle = e.target && e.target.closest && e.target.closest('.user-menu-theme-toggle');
            if (themeToggle) {
                e.preventDefault();
                e.stopPropagation();
                const li = themeToggle.closest('.user-menu-theme');
                if (!li) return;
                // close other nested menus within the same dropdown
                const rootMenu = li.closest('.dropdown-menu');
                if (rootMenu) {
                    rootMenu.querySelectorAll('.user-menu-theme.open').forEach(x => { if (x !== li) x.classList.remove('open'); });
                }
                li.classList.toggle('open');
                themeToggle.setAttribute('aria-expanded', li.classList.contains('open') ? 'true' : 'false');
                return;
            }

            const btn = e.target && e.target.closest && e.target.closest('[data-theme-choice]');
            if (!btn) return;
            e.preventDefault();
            e.stopPropagation();
            const choice = btn.getAttribute('data-theme-choice');
            if (choice) {
                setTheme(choice);
                const li = btn.closest('.user-menu-theme');
                const toggle = li && li.querySelector && li.querySelector('.user-menu-theme-toggle');
                if (li) li.classList.remove('open');
                if (toggle) toggle.setAttribute('aria-expanded', 'false');
            }
        }, false);

        // Close theme submenu when clicking outside
        document.addEventListener('click', function (e) {
            const open = document.querySelector('.user-menu-theme.open');
            if (!open) return;
            if (e.target && open.contains(e.target)) return;
            open.classList.remove('open');
            const toggle = open.querySelector('.user-menu-theme-toggle');
            if (toggle) toggle.setAttribute('aria-expanded', 'false');
        }, true);

        // Close theme submenu when the main user dropdown is hidden
        document.addEventListener('hidden.bs.dropdown', function (e) {
            const menu = e.target && e.target.querySelector && e.target.querySelector('.dropdown-menu');
            if (!menu) return;
            menu.querySelectorAll('.user-menu-theme.open').forEach(li => {
                li.classList.remove('open');
                const toggle = li.querySelector('.user-menu-theme-toggle');
                if (toggle) toggle.setAttribute('aria-expanded', 'false');
            });
        });

        // sidebar toggle elements: set initial aria-expanded but rely on delegated click handler
        qsa('[data-sidebar-toggle]').forEach(btn => {
            btn.setAttribute('aria-expanded', 'false');
        });

        // clickable table rows that have data-href
        document.addEventListener('click', function (e) {
            const tr = e.target && e.target.closest && e.target.closest('tr.clickable-row');
            if (!tr) return;
            // If click originated from a link or button inside the row, ignore
            if (e.target.closest && (e.target.closest('a') || e.target.closest('button') || e.target.closest('input'))) return;
            const href = tr.getAttribute('data-href');
            if (href) {
                window.location.href = href;
            }
        }, false);

        // Also attach to any .sidebar-item.has-arrow only when data-sidebar-toggle is NOT present
        // This is a fallback for markup that doesn't include the data attribute. If the
        // element has data-sidebar-toggle we already attached a handler above and must
        // not attach another one (would cause double-toggle due to the delegated handler).
        qsa('.sidebar-item.has-arrow').forEach(btn => {
            if (!btn.hasAttribute('data-sidebar-toggle')) {
                btn.setAttribute('aria-expanded', 'false');
                btn.addEventListener('click', (e) => {
                    const group = btn.closest('.sidebar-group');
                    if (!group) return;
                    const isOpen = group.classList.toggle('open');
                    btn.setAttribute('aria-expanded', isOpen);
                    if (isOpen) positionSidebarSublist(btn);
                });
            }
        });

        // Reposition any open sublists on resize so they stay in view
        window.addEventListener('resize', () => {
            qsa('.sidebar-group.open .sidebar-item.has-arrow').forEach(btn => positionSidebarSublist(btn));
        });

        // Keep sidebar groups open for pages that belong to them (persist open state for navigation)
        (function keepSidebarOpenForCurrent() {
            const path = location.pathname.toLowerCase();
            const hash = location.hash.replace(/^#/, '');

            // Knowledge group: open when on Knowledge pages or hash targets a kb- anchor
            if (path.includes('/knowledge') || hash.startsWith('kb-')) {
                const kbToggle = document.querySelector('[data-sidebar-toggle="sidebar-knowledge-base"]') || document.querySelector('.sidebar-item.has-arrow:nth-of-type(1)');
                if (kbToggle) {
                    const kg = kbToggle.closest('.sidebar-group');
                if (kg) {
                        kg.classList.add('open');
                        kbToggle.setAttribute('aria-expanded', 'true');
                        // do not call positionSidebarSublist on initial load —
                        // positioning/scrolling causes the sidebar to move while
                        // reading long articles. Keep the sublist statically placed
                        // inside the sidebar and let user interaction (click) handle
                        // dynamic positioning.
                    }
                }
            }

            // Service requests group: open when on Tickets pages
            if (path.includes('/tickets')) {
                const tToggle = document.querySelector('[data-sidebar-toggle="sidebar-service-requests"]');
                if (tToggle) {
                    const tg = tToggle.closest('.sidebar-group');
                    if (tg) {
                        tg.classList.add('open');
                        tToggle.setAttribute('aria-expanded', 'true');
                        // avoid positioning on load to prevent automatic sidebar scroll
                    }
                }
            }
        })();

        function positionSidebarSublist(btn) {
            try {
                if (!btn) return;
                const group = btn.closest('.sidebar-group');
                if (!group) return;
                const sub = group.querySelector('.sidebar-sublist');
                if (!sub) return;
                // compute top relative to the group so the sublist aligns with the toggle button
                const groupRect = group.getBoundingClientRect();
                const btnRect = btn.getBoundingClientRect();

                // Temporarily ensure visible to measure natural height
                const prevDisplay = sub.style.display;
                sub.style.display = 'flex';
                sub.style.maxHeight = '';
                const naturalHeight = sub.scrollHeight || 200;

                const margin = 16; // viewport margin
                const spaceBelow = window.innerHeight - btnRect.bottom - margin;
                const spaceAbove = btnRect.top - margin;

                // choose placement: prefer below, unless above has more space
                let chosenMax = Math.min(naturalHeight, Math.max(spaceBelow, spaceAbove, 80, Math.min(naturalHeight, window.innerHeight - (margin * 2))));
                if (spaceBelow >= spaceAbove) {
                    // place below the button
                    const top = btnRect.top - groupRect.top;
                    sub.style.top = top + 'px';
                } else {
                    // place above: align sublist bottom with button top
                    const top = btnRect.top - groupRect.top - (chosenMax - btnRect.height);
                    sub.style.top = Math.max(4, top) + 'px';
                }

                sub.style.maxHeight = Math.max(80, Math.min(chosenMax, window.innerHeight - margin * 2)) + 'px';
                // reset left to ensure it stays next to sidebar on narrow screens
                sub.style.left = 'calc(var(--sidebar-width) + 0.5rem)';
                // After positioning, ensure the sublist is visible within the scrollable sidebar
                ensureSublistVisible(sub, btn);
            } catch (e) { console.error(e); }
        }

        function ensureSublistVisible(sub, btn) {
            try {
                if (!sub || !btn) return;
                const sidebar = btn.closest('.sidebar');
                if (!sidebar) return;

                const sidebarRect = sidebar.getBoundingClientRect();
                const subRect = sub.getBoundingClientRect();
                const headerHeight = parseInt(getComputedStyle(document.documentElement).getPropertyValue('--header-height')) || 72;
                const margin = 12;

                // If sublist extends below viewport, scroll the sidebar down
                if (subRect.bottom > window.innerHeight - margin) {
                    const overflow = subRect.bottom - (window.innerHeight - margin);
                    // convert overflow to sidebar scroll coordinates
                    sidebar.scrollTop += Math.ceil(overflow + 8);
                }

                // If sublist top is above the visible area of sidebar (under header), scroll up
                if (subRect.top < sidebarRect.top + margin) {
                    const underflow = (sidebarRect.top + margin) - subRect.top;
                    sidebar.scrollTop -= Math.ceil(underflow + 8);
                }
            } catch (e) { console.error(e); }
        }

        // Bootstrap toast
        const toastEl = qs('#app-toast');
        let toastInstance = null;
        if (toastEl) toastInstance = bootstrap.Toast.getOrCreateInstance(toastEl);
        function showToast(msg) {
            if (!toastEl) return;
            const body = qs('#app-toast-body');
            if (body) body.textContent = msg;
            toastInstance.show();
        }

        // SignalR: keep ticket counts and pages in sync
        try {
            if (window.signalR || window.signalR === undefined) {
                const hubUrl = '/tickethub';
                const conn = new signalR.HubConnectionBuilder().withUrl(hubUrl).configureLogging(signalR.LogLevel.Information).build();
                conn.start().then(() => console.debug('SignalR connected')).catch(err => console.debug('SignalR start failed', err));

                conn.on('TicketEvent', (evt) => {
                    try {
                        if (evt && evt.message) showToast(evt.message);
                    } catch (e) { console.debug('ticket event toast failed', e); }
                });

                conn.on('TicketUpdated', (ticketId) => {
                    showToast('Ticket data refreshed.');
                    try {
                        // Refresh ongoing tickets count badge
                        fetch('/api/tickets', { headers: { 'X-Requested-With': 'XMLHttpRequest' } })
                            .then(r => r.json())
                            .then(list => {
                                if (Array.isArray(list)) {
                                    const cnt = list.filter(t => t.status !== 'Done').length;
                                    const el = document.getElementById('ongoingTicketsCount');
                                    if (el) el.textContent = String(cnt);
                                }
                            }).catch(() => { /* ignore */ });

                        // If we're on the Ongoing Tickets page, refresh the table body via AJAX
                        if (location.pathname.toLowerCase().includes('/tickets1') || location.pathname.toLowerCase().includes('/tickets')) {
                            // Fetch the tickets list partial via the existing Index route (returns full page); parse and replace table body
                            fetch(location.pathname + location.search, { headers: { 'X-Requested-With': 'XMLHttpRequest' } })
                                .then(r => r.text())
                                .then(html => {
                                    try {
                                        // Parse the returned HTML and extract the first <tbody> from it
                                        const parser = new DOMParser();
                                        const doc = parser.parseFromString(html, 'text/html');
                                        const newTbody = doc.querySelector('table tbody');
                                        const oldTbody = document.querySelector('table.equal-flex-table tbody');
                                        if (newTbody && oldTbody) {
                                            oldTbody.replaceWith(newTbody);
                                        }
                                    } catch (e) { console.error('replace tbody failed', e); }
                                }).catch(err => { console.debug('refresh tickets page failed', err); });
                        }
                    } catch (e) { console.error(e); }
                });
            }
        } catch (e) { console.debug('SignalR setup failed', e); }

        // Knowledge quick-create panel
        const kbPanel = document.getElementById('kbCreatePanel');
        const kbToggle = document.getElementById('kbCreateToggle');
        const kbClose = document.getElementById('kbCreateClose');
        const kbCancel = document.getElementById('kbCreateCancel');

        // Ticket quick-create toggle is handled later when ticket panel elements are initialized

        const kbEditor = document.getElementById('kbQuillEditor');
        const kbHidden = document.getElementById('kbDescHidden');
        const kbForm = document.getElementById('kbCreateForm');
        const kbTitle = document.getElementById('kbTitle');

        let kbQuill = null;

        function ensureKbQuill() {
            if (!kbEditor || !kbHidden) return;
            if (kbQuill) return;

            kbQuill = new Quill('#kbQuillEditor', { theme: 'snow', modules: { toolbar: '#kbQuillToolbar' } });
            kbQuill.on('text-change', function () { kbHidden.value = kbQuill.root.innerHTML; });
            kbHidden.value = kbQuill.root.innerHTML;
        }

        function clearKbForm() {
            if (kbTitle) kbTitle.value = '';
            if (kbHidden) kbHidden.value = '';
            if (kbQuill) kbQuill.setContents([]);
        }

        function showKbPanel() {
            if (!kbPanel) return;
            const other = document.getElementById('ticketCreatePanel');
            if (other) other.hidden = true;
            kbPanel.hidden = false;
            const main = document.getElementById('mainContent'); if (main) main.hidden = true;
            ensureKbQuill();
            kbPanel.scrollIntoView({ behavior: 'smooth', block: 'start' });
            setTimeout(() => { if (kbTitle) kbTitle.focus(); }, 100);
        }

        function hideKbPanel(clear = false) {
            if (!kbPanel) return;
            kbPanel.hidden = true;
            const main = document.getElementById('mainContent'); if (main) main.hidden = false;
            if (clear) clearKbForm();
        }

        if (kbToggle) kbToggle.addEventListener('click', () => showKbPanel());
        if (kbCancel) kbCancel.addEventListener('click', () => hideKbPanel(true));
        // topbar quick create button
        const ticketCreateToggleTop = document.getElementById('ticketCreateToggleTop');
        if (ticketCreateToggleTop) ticketCreateToggleTop.addEventListener('click', () => showTicketPanel());

        // ticket quick-create panel
        const ticketPanel = document.getElementById('ticketCreatePanel');
        // ticketToggle may be declared earlier; fetch again here for handler
        const ticketToggle = document.getElementById('ticketCreateToggle');
        const ticketClose = document.getElementById('ticketCreateClose');
        const ticketCancel = document.getElementById('ticketCreateCancel');

        const ticketEditor = document.getElementById('ticketQuillEditor');
        const ticketHidden = document.getElementById('ticketDescHidden');
        const ticketForm = document.getElementById('ticketCreateForm');
        const ticketTitle = document.getElementById('ticketTitle');

        let ticketQuill = null;

        function ensureTicketQuillInternal() {
            if (!ticketEditor || !ticketHidden) return;
            if (ticketQuill) return;
            ticketQuill = new Quill('#ticketQuillEditor', { theme: 'snow', modules: { toolbar: '#ticketQuillToolbar' } });
            ticketQuill.on('text-change', function () { ticketHidden.value = ticketQuill.root.innerHTML; });
            ticketHidden.value = ticketQuill.root.innerHTML;
        }

        function clearTicketForm() {
            if (ticketTitle) ticketTitle.value = '';
            if (ticketHidden) ticketHidden.value = '';
            if (ticketQuill) ticketQuill.setContents([]);
        }

        function showTicketPanel() {
            if (!ticketPanel) return;
            const other = document.getElementById('kbCreatePanel'); if (other) other.hidden = true;
            ticketPanel.hidden = false; const main = document.getElementById('mainContent'); if (main) main.hidden = true;
            ensureTicketQuillInternal(); ticketPanel.scrollIntoView({ behavior: 'smooth', block: 'start' });
            setTimeout(() => { if (ticketTitle) ticketTitle.focus(); }, 100);
        }

        // expose a global opener so inline markup or external scripts can open the panel reliably
        try { window.openTicketCreatePanel = showTicketPanel; } catch (e) { /* ignore in restricted contexts */ }

        function hideTicketPanel(clear = false) { if (!ticketPanel) return; ticketPanel.hidden = true; const main = document.getElementById('mainContent'); if (main) main.hidden = false; if (clear) clearTicketForm(); }

        const sidebarNewMenu = document.getElementById('sidebarNewMenu');
        const sidebarNewDropdown = document.getElementById('sidebarNewDropdown');
        const sidebarCreateTicketAction = document.getElementById('sidebarCreateTicketAction');
        const sidebarCreateArticleAction = document.getElementById('sidebarCreateArticleAction');

        function setSidebarNewMenu(open) {
            if (!sidebarNewMenu || !sidebarNewDropdown || !ticketToggle) return;
            sidebarNewMenu.classList.toggle('is-open', !!open);
            sidebarNewDropdown.hidden = !open;
            ticketToggle.setAttribute('aria-expanded', open ? 'true' : 'false');
        }

        if (ticketToggle) {
            ticketToggle.addEventListener('click', (e) => {
                try {
                    e.preventDefault();
                    e.stopPropagation();
                    const willOpen = !sidebarNewMenu || !sidebarNewMenu.classList.contains('is-open');
                    setSidebarNewMenu(willOpen);
                } catch (ex) { console.error(ex); }
            });
        }

        if (sidebarCreateTicketAction) {
            sidebarCreateTicketAction.addEventListener('click', (e) => {
                e.preventDefault();
                setSidebarNewMenu(false);
                showTicketPanel();
            });
        }

        if (sidebarCreateArticleAction) {
            sidebarCreateArticleAction.addEventListener('click', (e) => {
                e.preventDefault();
                setSidebarNewMenu(false);
                showKbPanel();
            });
        }

        document.addEventListener('click', function (e) {
            if (!sidebarNewMenu || !sidebarNewDropdown) return;
            if (sidebarNewMenu.contains(e.target)) return;
            setSidebarNewMenu(false);
        });

        document.addEventListener('keydown', function (e) {
            if (e.key === 'Escape') setSidebarNewMenu(false);
        });

        if (ticketCancel) ticketCancel.addEventListener('click', () => hideTicketPanel(true));

        // Handle star toggles in For You list
        document.addEventListener('click', function (e) {
            try {
                const starBtn = e.target.closest && e.target.closest('.for-you-star');
                if (!starBtn) return;
                const li = starBtn.closest('.for-you-item');
                if (!li) return;
                const id = li.dataset.ticketId;
                if (!id) return;

                fetch('/Tickets1/ToggleStar/' + id, { method: 'POST', headers: { 'X-Requested-With': 'XMLHttpRequest' } })
                    .then(r => r.json())
                    .then(json => {
                        if (json && json.starred !== undefined) {
                            starBtn.querySelector('.star-icon').textContent = json.starred ? '★' : '☆';
                            starBtn.setAttribute('aria-pressed', json.starred ? 'true' : 'false');
                        }
                    }).catch(err => console.error(err));

                e.preventDefault();
            } catch (ex) { console.error(ex); }
        });

        // Helpers
        function extractModelErrors(ms) {
            const result = {};
            for (const key in ms) {
                if (!ms.hasOwnProperty(key)) continue;
                const entry = ms[key];
                if (entry && entry.errors && entry.errors.length) {
                    result[key] = entry.errors.map(e => e.errorMessage || e.exception || '').filter(Boolean);
                }
            }
            return result;
        }

        function clearFieldErrors(form) {
            (form || document).querySelectorAll('.field-validation').forEach(el => el.textContent = '');
        }

        function applyFieldErrors(errors) {
            if (!errors) return;
            // clear any existing
            clearFieldErrors(document);
            for (const key in errors) {
                if (!Object.prototype.hasOwnProperty.call(errors, key)) continue;
                const messages = Array.isArray(errors[key]) ? errors[key].filter(Boolean) : [errors[key]];
                const text = messages.join(' ');

                // try exact match first
                let el = document.querySelector('[data-valmsg-for="' + key + '"]');
                if (!el) {
                    // try short name after last dot (e.g. 'ticket.Title' -> 'Title', 'Input.Title' -> 'Input.Title' already tried)
                    const short = key.includes('.') ? key.split('.').pop() : key;
                    el = document.querySelector('[data-valmsg-for="' + short + '"]');
                }
                if (!el) {
                    // try Input.<short>
                    const short = key.includes('.') ? key.split('.').pop() : key;
                    el = document.querySelector('[data-valmsg-for="Input.' + short + '"]');
                }

                if (el) el.textContent = text;
            }
        }

        // AJAX submit helper for forms that return JSON or validation errors
        async function ajaxPostForm(form, onSuccess) {
            const fd = new FormData(form);
            const resp = await fetch(form.action, { method: 'POST', body: fd, headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            const data = await resp.json().catch(() => ({}));
            if (!resp.ok) throw data;
            return data;
        }

        // KB form submit
        if (kbForm) {
            kbForm.addEventListener('submit', (e) => {
                e.preventDefault();
                ensureKbQuill(); if (kbQuill && kbHidden) kbHidden.value = kbQuill.root.innerHTML;
                ajaxPostForm(kbForm).then(json => {
                    hideKbPanel(true);
                    // Prefer navigating to the KB index category if provided
                    if (json && json.category) {
                        // Include createdId in query string when available so the index can render the created article
                        const cat = encodeURIComponent(json.category);
                        if (json && json.id) {
                            // Navigate to the KB index for the category and include createdId so the index can treat
                            // the created article specially (non-clickable, no description shown).
                            window.location.href = '/Knowledge/KbIndex?createdId=' + encodeURIComponent(json.id) + '&kbCategory=' + cat + '#kb-' + cat;
                        }
                        else {
                            window.location.href = '/Knowledge/KbIndex#kb-' + cat;
                        }
                        return;
                    }
                    if (json && json.id) { window.location.href = '/Knowledge/Details/' + encodeURIComponent(json.id); return; }
                    showToast(json.message || 'Knowledge article created.');
                }).catch(err => {
                    // If server returned validation errors, show them
                    if (err && err.errors) {
                        applyFieldErrors(err.errors);
                        // also show top-level toast
                        const msgs = [];
                        for (const k in err.errors) { if (Object.prototype.hasOwnProperty.call(err.errors, k)) msgs.push(...err.errors[k]); }
                        showToast(msgs.join(' '));
                        return;
                    }
                    console.error(err);
                    kbForm.submit();
                });
            });
        }

        // Toggle article description when clicking title buttons in KB index
        document.addEventListener('click', function (e) {
            try {
                const btn = e.target.closest && e.target.closest('.kb-toggle');
                if (!btn || !document.body.contains(btn)) return;
                const id = btn.getAttribute('data-id');
                if (!id) return;
                const content = document.getElementById('kb-article-' + id);
                if (!content) return;
                const isHidden = content.style.display === 'none' || content.style.display === '';
                content.style.display = isHidden ? 'block' : 'none';
                // update ARIA
                btn.setAttribute('aria-expanded', isHidden ? 'true' : 'false');
                content.setAttribute('aria-hidden', isHidden ? 'false' : 'true');
                // prevent default link behavior
                e.preventDefault();
            } catch (ex) { console.error(ex); }
        });

        // Ticket form submit
        if (ticketForm) {
            ticketForm.addEventListener('submit', (e) => {
                e.preventDefault();
                ensureTicketQuillInternal(); if (ticketQuill && ticketHidden) ticketHidden.value = ticketQuill.root.innerHTML;
                ajaxPostForm(ticketForm).then(json => {
                    hideTicketPanel(true);
                    // controller returns { success: true, id: <ticketId>, ... }
                    if (json && json.id) {
                        // send user to the MVC details page that actually exists for tickets list flow
                        window.location.href = '/Tickets1/Details/' + encodeURIComponent(json.id);
                        return;
                    }
                    showToast(json.message || 'Ticket created.');

                    // If server returned a new ticket id, update ongoing tickets count badge
                    try {
                        if (json && json.id) {
                            // fetch current count from server and update badge
                            fetch('/api/tickets', { headers: { 'X-Requested-With': 'XMLHttpRequest' } })
                                .then(r => r.json())
                                .then(list => {
                                    if (Array.isArray(list)) {
                                        const cnt = list.filter(t => t.status !== 'Done').length;
                                        const el = document.getElementById('ongoingTicketsCount');
                                        if (el) el.textContent = String(cnt);
                                    }
                                }).catch(() => { /* ignore */ });
                        }
                    } catch (e) { console.debug('update ongoing count failed', e); }
                }).catch(err => {
                    if (err && err.errors) {
                        applyFieldErrors(err.errors);
                        const msgs = [];
                        for (const k in err.errors) { if (Object.prototype.hasOwnProperty.call(err.errors, k)) msgs.push(...err.errors[k]); }
                        showToast(msgs.join(' '));
                        return;
                    }
                    console.error(err);
                    ticketForm.submit();
                });
            });
        }

        // Inline edit toggle on Details page
        window.toggleDetailsEdit = function (btn) {
            try {
                // leave the article content visible so charts/images never disappear
                const view = document.querySelector('.kb-article-view');
                const edit = document.querySelector('.kb-article-edit');
                if (edit) edit.classList.remove('d-none');
                // populate inputs from displayed view to ensure values are present
                try {
                    const titleInput = edit.querySelector('input[name="Input.Title"]');
                    const descTextarea = edit.querySelector('textarea[name="Input.Description"]');
                    // populate from page DOM
                    const h1 = document.querySelector('h1');
                    const titleText = h1 ? h1.childNodes[0].textContent.trim() : (document.querySelector('h1')?.innerText || '').trim();
                    const descText = document.querySelector('.kb-article-content')?.innerText || '';
                    if (titleInput) titleInput.value = titleText;
                    if (descTextarea) descTextarea.value = descText.trim();
                    // copy category into hidden input if present (category is displayed above page)
                    const catInput = edit.querySelector('input[name="Input.Category"]');
                    const catText = document.querySelector('.text-muted') ? document.querySelector('.text-muted').innerText.replace('Category:', '').trim() : '';
                    if (catInput && catText) catInput.value = catText;
                } catch (e) { console.debug('populate edit fields failed', e); }

                const first = edit && edit.querySelector('input,textarea'); if (first) first.focus();
            } catch (e) { console.error(e); }
        };

        document.querySelectorAll('.edit-cancel').forEach(btn => {
            btn.addEventListener('click', (e) => {
                const view = document.querySelector('.kb-article-view');
                const edit = document.querySelector('.kb-article-edit');
                if (view) view.classList.remove('d-none');
                if (edit) edit.classList.add('d-none');
            });
        });

        // Global search (topbar) - typeahead + Enter to full results
        (function initGlobalSearch() {
            const input = document.getElementById('globalSearchInput');
            const results = document.getElementById('globalSearchResults');
            if (!input || !results) return;

            let timer = null;
            let lastQ = '';
            let abort = null;

            function hide() {
                results.hidden = true;
                results.innerHTML = '';
            }

            function escapeHtml(str) {
                return String(str)
                    .replace(/&/g, '&amp;')
                    .replace(/</g, '&lt;')
                    .replace(/>/g, '&gt;')
                    .replace(/"/g, '&quot;')
                    .replace(/'/g, '&#39;');
            }

            function render(data) {
                const q = (data && data.query) ? String(data.query) : '';
                const tickets = (data && Array.isArray(data.tickets)) ? data.tickets : [];
                const articles = (data && Array.isArray(data.articles)) ? data.articles : [];

                // If input changed while we were fetching, ignore this render
                if (q !== lastQ) return;

                const parts = [];

                if (tickets.length) {
                    parts.push('<div class="search-group-title">Tickets</div>');
                    tickets.forEach(t => {
                        const href = '/Tickets/Details/' + t.id;
                        parts.push(
                            '<a class="search-item" role="option" href="' + href + '">'
                            + '<div class="search-item-title">#' + escapeHtml(t.id) + ' — ' + escapeHtml(t.title) + '</div>'
                            + (t.status ? '<div class="search-item-meta">' + escapeHtml(t.status) + '</div>' : '')
                            + '</a>'
                        );
                    });
                }

                if (articles.length) {
                    parts.push('<div class="search-group-title">Knowledge base</div>');
                    articles.forEach(a => {
                        const href = '/Knowledge/Details/' + a.id;
                        parts.push(
                            '<a class="search-item" role="option" href="' + href + '">'
                            + '<div class="search-item-title">' + escapeHtml(a.title) + '</div>'
                            + (a.category ? '<div class="search-item-meta">' + escapeHtml(a.category) + '</div>' : '')
                            + '</a>'
                        );
                    });
                }

                if (!tickets.length && !articles.length) {
                    parts.push('<div class="search-empty">No matches</div>');
                }

                // Always include a link to full results
                parts.push('<a class="search-item search-item-all" href="/Search?q=' + encodeURIComponent(q) + '">See all results</a>');

                results.innerHTML = parts.join('');
                results.hidden = false;
            }

            async function fetchSuggest(q) {
                try {
                    if (abort) abort.abort();
                    abort = new AbortController();
                    const resp = await fetch('/api/search?q=' + encodeURIComponent(q), {
                        method: 'GET',
                        headers: { 'Accept': 'application/json' },
                        signal: abort.signal
                    });
                    if (!resp.ok) { hide(); return; }
                    const data = await resp.json();
                    render(data);
                } catch (e) {
                    // Ignore aborts; hide for other errors
                    if (e && e.name === 'AbortError') return;
                    hide();
                }
            }

            input.addEventListener('input', () => {
                const q = String(input.value || '').trim();
                lastQ = q;
                if (timer) clearTimeout(timer);
                if (q.length < 2) { hide(); return; }
                timer = setTimeout(() => fetchSuggest(q), 180);
            });

            // hide on outside click
            document.addEventListener('click', (e) => {
                if (e.target === input || results.contains(e.target)) return;
                hide();
            }, true);

            // hide on escape
            input.addEventListener('keydown', (e) => {
                if (e.key === 'Escape') {
                    hide();
                    input.blur();
                }
            });

            // If you land on a page with a prefilled q, show suggestions on focus
            input.addEventListener('focus', () => {
                const q = String(input.value || '').trim();
                lastQ = q;
                if (q.length >= 2) fetchSuggest(q);
            });
        })();
    });
})();
