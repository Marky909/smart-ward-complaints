window.smartWard = {
    toggleMobileMenu: function (open) {
        const nav = document.getElementById('sw-mobile-drawer');
        const backdrop = document.getElementById('sw-drawer-backdrop');
        const btn = document.getElementById('sw-menu-btn');
        if (!nav || !backdrop) return;
        const shouldOpen = typeof open === 'boolean' ? open : !nav.classList.contains('open');
        nav.classList.toggle('open', shouldOpen);
        backdrop.classList.toggle('open', shouldOpen);
        if (btn) btn.setAttribute('aria-expanded', shouldOpen ? 'true' : 'false');
        document.body.classList.toggle('sw-no-scroll', shouldOpen);
    },

    togglePassword: function (inputId, btn) {
        const input = document.getElementById(inputId);
        if (!input) return;
        const show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        if (btn) {
            btn.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
            btn.textContent = show ? 'Hide' : 'Show';
        }
    },

    copyText: async function (text, btn) {
        try {
            if (navigator.clipboard && window.isSecureContext) {
                await navigator.clipboard.writeText(text);
            } else {
                const ta = document.createElement('textarea');
                ta.value = text;
                ta.style.position = 'fixed';
                ta.style.left = '-9999px';
                document.body.appendChild(ta);
                ta.focus();
                ta.select();
                document.execCommand('copy');
                document.body.removeChild(ta);
            }
            window.smartWard.toast('Copied: ' + text);
            if (btn) {
                const old = btn.textContent;
                btn.textContent = 'Copied!';
                setTimeout(() => { btn.textContent = old; }, 1600);
            }
        } catch {
            window.smartWard.toast('Could not copy automatically.');
        }
    },

    toast: function (message) {
        let host = document.getElementById('sw-toast-host');
        if (!host) {
            host = document.createElement('div');
            host.id = 'sw-toast-host';
            host.className = 'sw-toast-host';
            document.body.appendChild(host);
        }
        const el = document.createElement('div');
        el.className = 'sw-toast';
        el.setAttribute('role', 'status');
        el.textContent = message;
        host.appendChild(el);
        requestAnimationFrame(() => el.classList.add('show'));
        setTimeout(() => {
            el.classList.remove('show');
            setTimeout(() => el.remove(), 250);
        }, 2400);
    },

    scrollToId: function (id) {
        const el = document.getElementById(id);
        if (el) el.scrollIntoView({ behavior: 'smooth', block: 'center' });
    }
};

document.addEventListener('click', function (e) {
    const link = e.target.closest('#sw-mobile-drawer a');
    if (link) {
        window.smartWard.toggleMobileMenu(false);
    }
});

document.addEventListener('keydown', function (e) {
    if (e.key === 'Escape') {
        window.smartWard.toggleMobileMenu(false);
    }
});

window.addEventListener('resize', function () {
    if (window.innerWidth > 920) {
        window.smartWard.toggleMobileMenu(false);
    }
});

window.addEventListener('popstate', function () {
    window.smartWard.toggleMobileMenu(false);
});
