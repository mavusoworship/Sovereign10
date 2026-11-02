(function () {
    var deferredPrompt = null;

    if ('serviceWorker' in navigator) {
        window.addEventListener('load', function () {
            navigator.serviceWorker.register('/service-worker.js').catch(function () { });
        });
    }

    window.addEventListener('beforeinstallprompt', function (event) {
        event.preventDefault();
        deferredPrompt = event;
    });

    window.addEventListener('appinstalled', function () {
        deferredPrompt = null;
    });

    function isInstalled() {
        return (window.matchMedia && window.matchMedia('(display-mode: standalone)').matches)
            || window.navigator.standalone === true;
    }

    function isIos() {
        return /iphone|ipad|ipod/i.test(navigator.userAgent)
            || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
    }

    window.s10Pwa = {
        status: function () {
            if (isInstalled()) return 'installed';
            if (deferredPrompt) return 'available';
            if (isIos()) return 'ios';
            return 'unavailable';
        },
        install: async function () {
            if (!deferredPrompt) return 'unavailable';
            var prompt = deferredPrompt;
            deferredPrompt = null;
            prompt.prompt();
            var choice = await prompt.userChoice;
            return choice && choice.outcome === 'accepted' ? 'installed' : 'dismissed';
        }
    };
})();
