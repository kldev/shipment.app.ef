// The browser side of GlobalSearch.razor: what would be late from the server. Ctrl+K (Cmd+K) goes to the field, the
// arrows move the choice and not the caret, and the chosen result scrolls into view.

export function attach(input) {
    const shortcut = (e) => {
        if ((e.ctrlKey || e.metaKey) && !e.altKey && !e.shiftKey && e.key.toLowerCase() === "k") {
            // Behind an open dialog the page is inert: the shortcut would only lose the browser's own one.
            if (document.querySelector("dialog[open]")) return;
            e.preventDefault();
            input.focus();
            input.select();
        }
    };
    const arrows = (e) => {
        if (e.key === "ArrowUp" || e.key === "ArrowDown") e.preventDefault();
    };
    const choice = new MutationObserver(() =>
        document.getElementById(input.getAttribute("aria-activedescendant"))?.scrollIntoView({ block: "nearest" }),
    );
    document.addEventListener("keydown", shortcut);
    input.addEventListener("keydown", arrows);
    choice.observe(input, { attributeFilter: ["aria-activedescendant"] });

    return {
        dispose() {
            document.removeEventListener("keydown", shortcut);
            input.removeEventListener("keydown", arrows);
            choice.disconnect();
        },
    };
}
