import { registerAuthCallbacks } from "./api.js";
import { clearAuthState, getPrimaryRole, logout, restoreSession } from "./auth.js";
import { initializeLayout } from "./layout.js";
import { createRouter } from "./router.js";

async function bootstrapDashboard() {
    const bootScreen = document.getElementById("dashboard-boot-screen");
    const appShell = document.getElementById("crm-app");
    const bootError = document.getElementById("dashboard-boot-error");
    const bootErrorText = document.getElementById("dashboard-boot-error-text");

    let routerInstance = null;

    registerAuthCallbacks({
        onUnauthorized: () => {
            clearAuthState();
            window.location.replace("/login.html?reason=session_expired");
        },
        onForbidden: () => {
            if (routerInstance) {
                routerInstance.showAccessDenied();
            }
        }
    });

    try {
        const user = await restoreSession();
        if (!user) {
            window.location.replace("/login.html");
            return;
        }

        const primaryRole = getPrimaryRole();
        if (!primaryRole) {
            clearAuthState();
            window.location.replace("/login.html");
            return;
        }

        initializeLayout(user, primaryRole, logout);
        routerInstance = createRouter(user, primaryRole);

        bootScreen.classList.add("d-none");
        appShell.classList.remove("d-none");
        routerInstance.start();
    } catch (error) {
        bootScreen.querySelector(".spinner-border")?.classList.add("d-none");
        if (bootError && bootErrorText) {
            bootErrorText.textContent = error?.detail || "Unable to restore your session. Please sign in again.";
            bootError.classList.remove("d-none");
        }
    }
}

bootstrapDashboard();
