// The browser side of FocusHeading.razor. Only the browser knows whether somebody is at work on the new page already:
// the focus or a key at this address. The click or Enter that led here was still at the old one.

let usedAt = document.activeElement === document.body ? null : location.href;
for (const type of ["focusin", "keydown"]) document.addEventListener(type, () => (usedAt = location.href), true);

export function focusHeading() {
    if (usedAt === location.href && document.activeElement !== document.body) return;
    const heading = document.querySelector("h1");
    if (!heading) return;
    if (!heading.hasAttribute("tabindex")) heading.tabIndex = -1;
    heading.focus();
}
