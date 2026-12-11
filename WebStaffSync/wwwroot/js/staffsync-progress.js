(function (window, document) {
    "use strict";

    if (window.StaffSyncProgress) return;

    var activeRequests = 0;
    var pendingHide = null;
    var pageLoadComplete = document.readyState === "complete";
    var elementId = "staffSyncProgress";
    var messageId = "staffSyncProgressMessage";

    function getElement() {
        return document.getElementById(elementId);
    }

    function setMessage(message) {
        var messageElement = document.getElementById(messageId);
        if (messageElement && message) messageElement.textContent = message;
    }

    function show(message) {
        if (pendingHide) {
            window.clearTimeout(pendingHide);
            pendingHide = null;
        }

        setMessage(message || "Processing your request...");
        var element = getElement();
        if (element) {
            element.classList.add("is-active");
            element.setAttribute("aria-hidden", "false");
        }
    }

    function hideIfIdle() {
        if (activeRequests > 0 || !pageLoadComplete) return;

        if (pendingHide) window.clearTimeout(pendingHide);
        pendingHide = window.setTimeout(function () {
            if (activeRequests !== 0 || !pageLoadComplete) return;
            var element = getElement();
            if (element) {
                element.classList.remove("is-active");
                element.setAttribute("aria-hidden", "true");
            }
            pendingHide = null;
        }, 180);
    }

    function start(message) {
        activeRequests += 1;
        show(message);
    }

    function stop() {
        activeRequests = Math.max(0, activeRequests - 1);
        hideIfIdle();
    }

    window.StaffSyncProgress = {
        start: start,
        stop: stop,
        show: show,
        finish: function () {
            activeRequests = 0;
            pageLoadComplete = true;
            hideIfIdle();
        },
        setMessage: setMessage
    };

    // Observe Fetch requests. The original response/error behaviour is preserved.
    if (typeof window.fetch === "function") {
        var originalFetch = window.fetch;
        window.fetch = function () {
            start();
            var result;
            try {
                result = originalFetch.apply(this, arguments);
            } catch (error) {
                stop();
                throw error;
            }
            return Promise.resolve(result).finally(stop);
        };
    }

    // Observe XMLHttpRequest requests (including jQuery/Kendo AJAX calls).
    if (window.XMLHttpRequest && window.XMLHttpRequest.prototype) {
        var originalSend = window.XMLHttpRequest.prototype.send;
        window.XMLHttpRequest.prototype.send = function () {
            var xhr = this;
            var completed = false;

            function finishRequest() {
                if (completed) return;
                completed = true;
                stop();
            }

            start();
            xhr.addEventListener("loadend", finishRequest, { once: true });

            try {
                return originalSend.apply(xhr, arguments);
            } catch (error) {
                finishRequest();
                throw error;
            }
        };
    }

    // Hide the initial page-load indicator only after the browser load event
    // and all tracked requests have completed.
    if (pageLoadComplete) {
        window.setTimeout(hideIfIdle, 0);
    } else {
        window.addEventListener("load", function () {
            pageLoadComplete = true;
            hideIfIdle();
        }, { once: true });
    }

    // Restore a clean state when returning to a page from the back/forward cache.
    window.addEventListener("pageshow", function (event) {
        if (event.persisted) {
            activeRequests = 0;
            pageLoadComplete = true;
            hideIfIdle();
        }
    });

    // Provide progress feedback for normal same-tab navigation and form posts.
    document.addEventListener("click", function (event) {
        var link = event.target && event.target.closest
            ? event.target.closest("a[href]") : null;

        if (!link || event.defaultPrevented || event.button !== 0 ||
            event.ctrlKey || event.metaKey || event.shiftKey || event.altKey ||
            link.target === "_blank" || link.hasAttribute("download")) return;

        var href = link.getAttribute("href");
        if (!href || href.charAt(0) === "#" ||
            /^\s*javascript:/i.test(href) ||
            link.getAttribute("data-no-progress") === "true") return;

        show("Loading your page...");
    }, true);

    document.addEventListener("submit", function (event) {
        var form = event.target;
        if (form && form.getAttribute("data-no-progress") !== "true") {
            show("Processing your request...");
        }
    }, true);

})(window, document);
