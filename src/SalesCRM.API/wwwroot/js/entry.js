import { restoreSession } from "./auth.js";

async function bootstrapEntry() {
    const statusText = document.getElementById("entry-status-text");
    const errorBox = document.getElementById("entry-error-box");

    try {
        const user = await restoreSession();
        if (user) {
            window.location.replace("/dashboard.html");
            return;
        }
        window.location.replace("/login.html");
    } catch (error) {
        if (statusText) {
            statusText.classList.add("d-none");
        }
        if (errorBox) {
            errorBox.textContent = error?.detail || "Unable to verify session right now. Please sign in.";
            errorBox.classList.remove("d-none");
        }
    }
}

bootstrapEntry();
