export const ROLES = Object.freeze({
    SuperAdmin: "SuperAdmin",
    Manager: "Manager",
    SalesAgent: "SalesAgent"
});

const ROLE_NAVIGATION = Object.freeze({
    [ROLES.SuperAdmin]: [
        {
            key: "dashboard",
            label: "Dashboard",
            icon: "bi-grid-1x2",
            pageTitle: "Administration Dashboard",
            description: "Welcome to your SalesCRM administration dashboard."
        },
        {
            key: "users",
            label: "Users",
            icon: "bi-people",
            pageTitle: "User & Role Management",
            description: "Provision Managers and Sales Executive Agents, manage account status, and govern access."
        },
        {
            key: "leads",
            label: "Leads",
            icon: "bi-funnel",
            pageTitle: "Leads Management",
            description: "Capture, qualify, assign, and track incoming sales leads across the organization."
        },
        {
            key: "customers",
            label: "Customers",
            icon: "bi-building",
            pageTitle: "Customer Accounts",
            description: "Manage converted accounts, primary contacts, and assigned account owners."
        },
        {
            key: "follow-ups",
            label: "Follow-ups",
            icon: "bi-calendar-check",
            pageTitle: "Follow-up Schedule",
            description: "Monitor scheduled calls, demos, and overdue follow-up commitments across teams."
        },
        {
            key: "activities",
            label: "Activities",
            icon: "bi-clock-history",
            pageTitle: "Activity & Audit Timeline",
            description: "Review customer interactions, pipeline changes, and system audit trails."
        },
        {
            key: "reports",
            label: "Reports",
            icon: "bi-bar-chart-line",
            pageTitle: "Sales Reports",
            description: "Analyze pipeline conversion rates, agent performance, and revenue trends."
        },
        {
            key: "settings",
            label: "Settings",
            icon: "bi-sliders",
            pageTitle: "System Settings",
            description: "Configure organization-wide CRM preferences, pipeline stages, and security policies."
        }
    ],
    [ROLES.Manager]: [
        {
            key: "dashboard",
            label: "Dashboard",
            icon: "bi-grid-1x2",
            pageTitle: "Operations Dashboard",
            description: "Manage your sales team and monitor operations."
        },
        {
            key: "sales-agents",
            label: "Sales Agents",
            icon: "bi-person-badge",
            pageTitle: "Sales Agents",
            description: "Manage your team of Sales Executive Agents and monitor workload distribution."
        },
        {
            key: "leads",
            label: "Leads",
            icon: "bi-funnel",
            pageTitle: "Leads & Assignment",
            description: "Review incoming leads and assign or reassign ownership to Sales Agents."
        },
        {
            key: "customers",
            label: "Customers",
            icon: "bi-building",
            pageTitle: "Customer Accounts",
            description: "Oversee active customer accounts and post-conversion ownership."
        },
        {
            key: "follow-ups",
            label: "Follow-ups",
            icon: "bi-calendar-check",
            pageTitle: "Team Follow-ups",
            description: "Track scheduled team follow-ups and ensure timely lead engagement."
        },
        {
            key: "activities",
            label: "Activities",
            icon: "bi-clock-history",
            pageTitle: "Team Activities",
            description: "Inspect sales call logs, meetings, and status updates across your team."
        },
        {
            key: "reports",
            label: "Reports",
            icon: "bi-bar-chart-line",
            pageTitle: "Team Performance Reports",
            description: "Evaluate team conversion metrics, pipeline health, and agent output."
        }
    ],
    [ROLES.SalesAgent]: [
        {
            key: "dashboard",
            label: "Dashboard",
            icon: "bi-grid-1x2",
            pageTitle: "Agent Workspace",
            description: "Welcome back. Manage your assigned sales activities."
        },
        {
            key: "my-leads",
            label: "My Leads",
            icon: "bi-funnel",
            pageTitle: "My Assigned Leads",
            description: "Work strictly on leads assigned to your account and advance pipeline stages."
        },
        {
            key: "my-customers",
            label: "My Customers",
            icon: "bi-building",
            pageTitle: "My Customers",
            description: "Manage customer accounts converted from your assigned pipeline."
        },
        {
            key: "my-follow-ups",
            label: "My Follow-ups",
            icon: "bi-calendar-check",
            pageTitle: "My Follow-ups",
            description: "Stay on top of your upcoming calls, emails, and scheduled meetings."
        },
        {
            key: "activities",
            label: "Activities",
            icon: "bi-clock-history",
            pageTitle: "My Activities",
            description: "Log and review interactions for your assigned leads and customers."
        },
        {
            key: "my-profile",
            label: "My Profile",
            icon: "bi-person-circle",
            pageTitle: "My Profile",
            description: "View your authenticated SalesCRM account details and assigned role."
        }
    ]
});

export function getNavigationForRole(role) {
    return ROLE_NAVIGATION[role] || [];
}

export function findNavItemForRole(role, routeKey) {
    const items = getNavigationForRole(role);
    return items.find((item) => item.key === routeKey) || null;
}

export function getLandingTemplatePath(role) {
    switch (role) {
        case ROLES.SuperAdmin:
            return "/pages/superadmin.html";
        case ROLES.Manager:
            return "/pages/manager.html";
        case ROLES.SalesAgent:
            return "/pages/salesagent.html";
        default:
            return null;
    }
}

export function getRoleBadgeMetadata(role) {
    switch (role) {
        case ROLES.SuperAdmin:
            return { label: "SuperAdmin", cssClass: "role-superadmin", icon: "bi-shield-lock" };
        case ROLES.Manager:
            return { label: "Manager", cssClass: "role-manager", icon: "bi-briefcase" };
        case ROLES.SalesAgent:
            return { label: "SalesAgent", cssClass: "role-salesagent", icon: "bi-person-check" };
        default:
            return { label: "Authenticated", cssClass: "", icon: "bi-person" };
    }
}
