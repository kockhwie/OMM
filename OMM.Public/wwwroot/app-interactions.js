/**
 * @typedef {{ getOrCreateInstance: (element: Element, options: object) => unknown,
 *             getInstance: (element: Element) => ({ hide: () => void } | null) }} TooltipApi
 * @typedef {{ Tooltip: TooltipApi }} BootstrapApi
 * @typedef {{ init: () => void, hideAll: () => void }} TooltipHelpers
 */

const ommWindow = /** @type {Window & {
    bootstrap: BootstrapApi,
    ommTooltips: TooltipHelpers,
    scrollActiveDecisionStep: () => void
}} */ (window);

ommWindow.ommTooltips = {
    init: function () {
        document.querySelectorAll('[data-bs-toggle="tooltip"]').forEach(element =>
            ommWindow.bootstrap.Tooltip.getOrCreateInstance(element, {
                container: 'body',
                boundary: 'viewport',
                trigger: element.closest('.dashboard-sidebar') ? 'hover' : 'hover focus'
            }));
    },
    hideAll: function () {
        document.querySelectorAll('[data-bs-toggle="tooltip"]').forEach(element => {
            const tooltip = ommWindow.bootstrap.Tooltip.getInstance(element);
            if (tooltip) {
                tooltip.hide();
            }
        });
    }
};

document.addEventListener('click', function (event) {
    if (event.target instanceof Element && event.target.closest('.dashboard-sidebar [data-bs-toggle="tooltip"]')) {
        ommWindow.ommTooltips.hideAll();
    }
}, true);

ommWindow.scrollActiveDecisionStep = function () {
    const element = document.querySelector('.decision-tree-node.is-current');
    if (element) {
        element.scrollIntoView({ behavior: 'smooth', block: 'nearest', inline: 'center' });
    }
};

ommWindow.ommTooltips.init();
document.addEventListener('enhancedload', ommWindow.ommTooltips.init);
new MutationObserver(ommWindow.ommTooltips.init).observe(document.body, {
    childList: true,
    subtree: true
});

document.addEventListener('wheel', function (event) {
    if (!(event.target instanceof Element)) {
        return;
    }

    const tree = event.target.closest('.decision-tree');
    if (tree instanceof HTMLElement && tree.scrollWidth > tree.clientWidth) {
        if (Math.abs(event.deltaY) > Math.abs(event.deltaX)) {
            tree.scrollLeft += event.deltaY;
            event.preventDefault();
        }
    }
}, { passive: false });