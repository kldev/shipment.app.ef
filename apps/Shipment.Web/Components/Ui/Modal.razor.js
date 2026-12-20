// The browser side of Modal.razor: showModal() keeps the focus inside and the page behind inert. Closing is the
// component's decision (OnClose), so Esc only asks for it.

export function open(element, dotnet) {
    const opener = document.activeElement;

    element.addEventListener("cancel", (e) => {
        // Only the dialog's own Esc: "cancel" also comes up from a file field.
        if (e.target !== element) return;
        e.preventDefault();
        dotnet.invokeMethodAsync("CloseAsync");
    });
    element.showModal();
    // The first field, not the close button the browser would choose.
    element.querySelector("input:not([type=checkbox]), select, textarea")?.focus();

    return {
        dispose() {
            if (element.isConnected) element.close();
            // Blazor has usually removed the element already, and the focus fell to the page: back to where it was.
            if (document.activeElement === document.body && opener?.isConnected) opener.focus();
        },
    };
}
