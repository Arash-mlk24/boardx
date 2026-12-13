// Scrolls the selected list tab into view on phones; the page owns all behaviour.
export function reveal() {
    requestAnimationFrame(() => document.querySelector('[data-tab-active="true"]')
        ?.scrollIntoView({ inline: 'center', block: 'nearest', behavior: 'smooth' }));
}
