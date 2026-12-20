// The browser side of GlobalSearch.razor: what would be late from the server. The arrows move the choice and not the
// caret, and the chosen result scrolls into view. Ctrl+K is in App.razor.

export function attach(input) {
    const arrows = (e) => {
        if (e.key === "ArrowUp" || e.key === "ArrowDown") e.preventDefault();
    };
    const choice = new MutationObserver(() =>
        document.getElementById(input.getAttribute("aria-activedescendant"))?.scrollIntoView({ block: "nearest" }),
    );
    input.addEventListener("keydown", arrows);
    choice.observe(input, { attributeFilter: ["aria-activedescendant"] });

    return {
        dispose() {
            input.removeEventListener("keydown", arrows);
            choice.disconnect();
        },
    };
}
