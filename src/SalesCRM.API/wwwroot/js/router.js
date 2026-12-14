import { destroyAllCharts } from "./charts.js";
import { initializeLiveDashboard } from "./dashboardData.js";
import { setActiveNavAndBreadcrumb } from "./layout.js";
import { findNavItemForRole, getLandingTemplatePath } from "./navigation.js";

const templateCache = new Map();

export function createRouter(user, primaryRole) {
    const loadingEl = document.getElementById("view-loading");
    const errorEl = document.getElementById("view-error");
    const errorTextEl = document.getElementById("view-error-message");
    const containerEl = document.getElementById("view-container");

    async function navigateCurrentHash() {
        const routeKey = parseHashRoute();
        await renderRoute(routeKey);
    }

    async function renderRoute(routeKey) {
        destroyAllCharts();
        hideStates();

        if (routeKey === "access-denied") {
            setActiveNavAndBreadcrumb(primaryRole, "", "Access Denied");
            renderAccessDenied();
            return;
        }

        if (routeKey === "profile" || routeKey === "my-profile") {
            const isAgentProfile = routeKey === "my-profile" && primaryRole === "SalesAgent";
            setActiveNavAndBreadcrumb(primaryRole, isAgentProfile ? "my-profile" : "", "My Profile");
            renderProfileView(user, primaryRole);
            return;
        }

        const navItem = findNavItemForRole(primaryRole, routeKey);
        if (!navItem) {
            // Client-side UI route guard; backend authorization enforces real API access.
            setActiveNavAndBreadcrumb(primaryRole, "", "Access Denied");
            renderAccessDenied();
            return;
        }

        setActiveNavAndBreadcrumb(primaryRole, navItem.key, navItem.label);

        if (navItem.key === "dashboard") {
            await renderRoleDashboard(primaryRole);
            return;
        }

        renderComingSoonView(navItem);
    }

    async function renderRoleDashboard(role) {
        const templatePath = getLandingTemplatePath(role);
        if (!templatePath) {
            renderAccessDenied();
            return;
        }

        showLoading();
        try {
            let html = templateCache.get(templatePath);
            if (!html) {
                const response = await fetch(templatePath, { credentials: "same-origin" });
                if (!response.ok) {
                    throw new Error("Unable to load dashboard template.");
                }
                html = await response.text();
                templateCache.set(templatePath, html);
            }

            const parser = new DOMParser();
            const parsed = parser.parseFromString(html, "text/html");
            containerEl.replaceChildren(...parsed.body.childNodes);

            const displayNameEl = containerEl.querySelector("[data-user-display-name]");
            if (displayNameEl) {
                displayNameEl.textContent = user.displayName || user.email;
            }

            const navButtons = containerEl.querySelectorAll("[data-route]");
            for (const btn of navButtons) {
                btn.addEventListener("click", () => {
                    window.location.hash = `#/${btn.dataset.route}`;
                });
            }

            hideLoading();
            containerEl.classList.remove("d-none");

            initializeLiveDashboard(role);
        } catch (err) {
            hideLoading();
            showError(err?.message || "Failed to load the dashboard view.");
        }
    }

    function renderComingSoonView(navItem) {
        const wrapper = document.createElement("section");
        wrapper.className = "crm-empty-state";

        const iconWrap = document.createElement("div");
        iconWrap.className = "crm-empty-icon";
        const icon = document.createElement("i");
        icon.className = `bi ${navItem.icon}`;
        icon.setAttribute("aria-hidden", "true");
        iconWrap.appendChild(icon);

        const pill = document.createElement("span");
        pill.className = "crm-status-pill mb-3";
        pill.textContent = "Coming Soon";

        const heading = document.createElement("h2");
        heading.className = "h4 fw-bold mb-2";
        heading.textContent = navItem.pageTitle;

        const desc = document.createElement("p");
        desc.className = "text-secondary mb-4";
        desc.textContent = `${navItem.description} This module will be implemented in an upcoming phase.`;

        const backBtn = document.createElement("a");
        backBtn.href = "#/dashboard";
        backBtn.className = "btn btn-outline-primary btn-sm px-3";
        backBtn.textContent = "Return to Dashboard";

        wrapper.append(iconWrap, pill, heading, desc, backBtn);
        containerEl.replaceChildren(wrapper);
        containerEl.classList.remove("d-none");
    }

    function renderProfileView(profile, role) {
        const card = document.createElement("section");
        card.className = "crm-surface-card";

        const header = document.createElement("div");
        header.className = "d-flex flex-wrap align-items-center justify-content-between gap-2 pb-3 mb-3 border-bottom";

        const titleWrap = document.createElement("div");
        const h2 = document.createElement("h2");
        h2.className = "h5 fw-bold mb-1";
        h2.textContent = "Account Profile";
        const sub = document.createElement("p");
        sub.className = "text-secondary small mb-0";
        sub.textContent = "Authenticated profile retrieved from /api/v1/auth/me.";
        titleWrap.append(h2, sub);

        const backLink = document.createElement("a");
        backLink.href = "#/dashboard";
        backLink.className = "btn btn-outline-secondary btn-sm";
        backLink.textContent = "Back to Dashboard";

        header.append(titleWrap, backLink);

        const grid = document.createElement("dl");
        grid.className = "row g-3 mb-0";

        const fields = [
            ["Display Name", profile.displayName || "—"],
            ["Email", profile.email || "—"],
            ["Assigned Role", role || (profile.roles && profile.roles.join(", ")) || "—"],
            ["Account Status", profile.isActive ? "Active" : "Inactive"],
            ["User ID", profile.userId || "—"]
        ];

        for (const [label, value] of fields) {
            const dt = document.createElement("dt");
            dt.className = "col-sm-3 text-secondary fw-semibold small";
            dt.textContent = label;

            const dd = document.createElement("dd");
            dd.className = "col-sm-9 mb-0 fw-medium";
            dd.textContent = value;

            grid.append(dt, dd);
        }

        card.append(header, grid);
        containerEl.replaceChildren(card);
        containerEl.classList.remove("d-none");
    }

    function renderAccessDenied() {
        const wrapper = document.createElement("section");
        wrapper.className = "crm-empty-state";

        const iconWrap = document.createElement("div");
        iconWrap.className = "crm-empty-icon icon-danger";
        const icon = document.createElement("i");
        icon.className = "bi bi-shield-exclamation";
        icon.setAttribute("aria-hidden", "true");
        iconWrap.appendChild(icon);

        const heading = document.createElement("h2");
        heading.className = "h4 fw-bold mb-2";
        heading.textContent = "Access Denied (403)";

        const desc = document.createElement("p");
        desc.className = "text-secondary mb-4";
        desc.textContent = "You do not have permission to view this section with your current role.";

        const backBtn = document.createElement("a");
        backBtn.href = "#/dashboard";
        backBtn.className = "btn btn-primary btn-sm px-3";
        backBtn.textContent = "Go to My Dashboard";

        wrapper.append(iconWrap, heading, desc, backBtn);
        containerEl.replaceChildren(wrapper);
        containerEl.classList.remove("d-none");
    }

    function showLoading() {
        loadingEl.classList.remove("d-none");
    }

    function hideLoading() {
        loadingEl.classList.add("d-none");
    }

    function showError(message) {
        errorTextEl.textContent = message;
        errorEl.classList.remove("d-none");
    }

    function hideStates() {
        loadingEl.classList.add("d-none");
        errorEl.classList.add("d-none");
        containerEl.classList.add("d-none");
    }

    return {
        start() {
            window.addEventListener("hashchange", navigateCurrentHash);
            if (!window.location.hash || window.location.hash === "#") {
                window.location.replace("#/dashboard");
                return;
            }
            navigateCurrentHash();
        },
        showAccessDenied() {
            window.location.hash = "#/access-denied";
        }
    };
}

function parseHashRoute() {
    const raw = window.location.hash || "#/dashboard";
    const cleaned = raw.replace(/^#\/?/, "").trim().toLowerCase();
    return cleaned || "dashboard";
}
