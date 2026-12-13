import { getNavigationForRole, getRoleBadgeMetadata } from "./navigation.js";

const MOBILE_BREAKPOINT = 992;

export function initializeLayout(user, primaryRole, onLogout) {
    const appShell = document.getElementById("crm-app");
    const navList = document.getElementById("sidebar-nav-list");
    const sidebarToggleBtn = document.getElementById("sidebar-toggle-btn");
    const mobileCloseBtn = document.getElementById("sidebar-mobile-close");
    const sidebarBackdrop = document.getElementById("sidebar-backdrop");
    const roleBadgeEl = document.getElementById("topbar-role-badge");
    const userAvatarEl = document.getElementById("topbar-user-avatar");
    const userNameEl = document.getElementById("topbar-user-name");
    const dropdownNameEl = document.getElementById("dropdown-user-name");
    const dropdownEmailEl = document.getElementById("dropdown-user-email");
    const logoutBtn = document.getElementById("logout-btn");
    const profileLink = document.getElementById("dropdown-profile-link");

    // Populate user identity & role badge safely via textContent (never innerHTML).
    const displayName = user.displayName || user.email || "User";
    userAvatarEl.textContent = getInitials(displayName);
    userNameEl.textContent = displayName;
    dropdownNameEl.textContent = displayName;
    dropdownEmailEl.textContent = user.email || "";

    const badge = getRoleBadgeMetadata(primaryRole);
    roleBadgeEl.className = `crm-role-badge ${badge.cssClass}`;
    roleBadgeEl.replaceChildren();
    const badgeIcon = document.createElement("i");
    badgeIcon.className = `bi ${badge.icon}`;
    badgeIcon.setAttribute("aria-hidden", "true");
    const badgeText = document.createElement("span");
    badgeText.textContent = badge.label;
    roleBadgeEl.append(badgeIcon, badgeText);

    // Populate role-specific sidebar links.
    const navItems = getNavigationForRole(primaryRole);
    navList.replaceChildren();

    for (const item of navItems) {
        const li = document.createElement("li");
        const link = document.createElement("a");
        link.href = `#/${item.key}`;
        link.className = "crm-nav-link";
        link.dataset.routeKey = item.key;

        const icon = document.createElement("i");
        icon.className = `bi ${item.icon}`;
        icon.setAttribute("aria-hidden", "true");

        const label = document.createElement("span");
        label.className = "crm-nav-label";
        label.textContent = item.label;

        link.append(icon, label);
        link.addEventListener("click", () => closeMobileSidebar(appShell));
        li.appendChild(link);
        navList.appendChild(li);
    }

    profileLink.href = primaryRole === "SalesAgent" ? "#/my-profile" : "#/profile";

    sidebarToggleBtn.addEventListener("click", () => {
        if (window.innerWidth < MOBILE_BREAKPOINT) {
            appShell.classList.toggle("sidebar-mobile-open");
        } else {
            const collapsed = appShell.classList.toggle("sidebar-collapsed");
            sidebarToggleBtn.setAttribute("aria-expanded", String(!collapsed));
        }
    });

    mobileCloseBtn.addEventListener("click", () => closeMobileSidebar(appShell));
    sidebarBackdrop.addEventListener("click", () => closeMobileSidebar(appShell));

    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape") {
            closeMobileSidebar(appShell);
        }
    });

    logoutBtn.addEventListener("click", async () => {
        logoutBtn.disabled = true;
        await onLogout();
    });
}

export function setActiveNavAndBreadcrumb(primaryRole, routeKey, pageLabel) {
    const links = document.querySelectorAll("#sidebar-nav-list .crm-nav-link");
    for (const link of links) {
        const isMatch = link.dataset.routeKey === routeKey;
        link.classList.toggle("active", isMatch);
        if (isMatch) {
            link.setAttribute("aria-current", "page");
        } else {
            link.removeAttribute("aria-current");
        }
    }

    const breadcrumbRole = document.getElementById("breadcrumb-role");
    const breadcrumbPage = document.getElementById("breadcrumb-page");
    if (breadcrumbRole) {
        breadcrumbRole.textContent = primaryRole || "Workspace";
    }
    if (breadcrumbPage) {
        breadcrumbPage.textContent = pageLabel || "Dashboard";
    }
}

function closeMobileSidebar(appShell) {
    appShell.classList.remove("sidebar-mobile-open");
}

function getInitials(name) {
    const parts = String(name).trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) {
        return "U";
    }
    if (parts.length === 1) {
        return parts[0].slice(0, 2).toUpperCase();
    }
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
}
