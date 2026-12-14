import { apiFetch } from "./api.js";
import { renderLeadDistributionChart, renderMonthlyTrendsChart } from "./charts.js";

const currencyFormatter = new Intl.NumberFormat("en-US", {
    style: "currency",
    currency: "USD",
    maximumFractionDigits: 2
});

const dateTimeFormatter = new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short"
});

let currentRange = "last30Days";
let activeAbortController = null;

export function initializeLiveDashboard(primaryRole) {
    const rangeSelect = document.getElementById("dashboard-range-select");
    const refreshBtn = document.getElementById("dashboard-refresh-btn");

    if (rangeSelect) {
        rangeSelect.value = currentRange;
        rangeSelect.addEventListener("change", () => {
            currentRange = rangeSelect.value;
            loadAndRenderDashboard(primaryRole, currentRange);
        });
    }

    if (refreshBtn) {
        refreshBtn.addEventListener("click", () => {
            loadAndRenderDashboard(primaryRole, currentRange);
        });
    }

    loadAndRenderDashboard(primaryRole, currentRange);
}

async function loadAndRenderDashboard(primaryRole, range) {
    if (activeAbortController) {
        activeAbortController.abort();
    }
    activeAbortController = new AbortController();

    const loadingEl = document.getElementById("dashboard-data-loading");
    const errorEl = document.getElementById("dashboard-data-error");
    const errorMsgEl = document.getElementById("dashboard-data-error-text");
    const contentEl = document.getElementById("dashboard-data-content");
    const refreshBtn = document.getElementById("dashboard-refresh-btn");
    const rangeSelect = document.getElementById("dashboard-range-select");

    setDashboardBusy(true);
    if (errorEl) {
        errorEl.classList.add("d-none");
    }

    try {
        const query = encodeURIComponent(range);
        const overview = await apiFetch(`/api/v1/dashboard/overview?range=${query}`, {
            method: "GET"
        });

        renderOverviewMetadata(overview);

        if (primaryRole === "SuperAdmin" && overview.superAdmin) {
            renderSuperAdminDashboard(overview.superAdmin);
        } else if (primaryRole === "Manager" && overview.manager) {
            renderManagerDashboard(overview.manager);
        } else if (primaryRole === "SalesAgent" && overview.salesAgent) {
            renderSalesAgentDashboard(overview.salesAgent);
        } else {
            throw new Error("Dashboard data does not match the authenticated role.");
        }

        if (contentEl) {
            contentEl.classList.remove("d-none");
        }
    } catch (error) {
        if (error?.name === "AbortError") {
            return;
        }
        if (errorEl && errorMsgEl) {
            errorMsgEl.textContent = error?.detail || error?.message || "Unable to load dashboard statistics.";
            errorEl.classList.remove("d-none");
        }
    } finally {
        setDashboardBusy(false);
    }

    function setDashboardBusy(busy) {
        if (loadingEl) {
            loadingEl.classList.toggle("d-none", !busy);
        }
        if (refreshBtn) {
            refreshBtn.disabled = busy;
        }
        if (rangeSelect) {
            rangeSelect.disabled = busy;
        }
    }
}

function renderOverviewMetadata(overview) {
    const updatedEl = document.getElementById("dashboard-last-updated");
    if (updatedEl && overview?.generatedAtUtc) {
        updatedEl.textContent = `${overview.rangeLabel} · Updated ${formatDateTime(overview.generatedAtUtc)}`;
    }
}

function renderSuperAdminDashboard(data) {
    renderKpiGrid("kpi-grid", [
        { label: "Total Users", value: data.totalUsers, icon: "bi-people", subtext: `${data.activeUsers} active accounts` },
        { label: "Managers & Agents", value: `${data.totalManagers} / ${data.totalSalesAgents}`, icon: "bi-diagram-3", subtext: `${data.unassignedSalesAgents} unassigned agents` },
        { label: "Total Leads", value: data.totalLeads, icon: "bi-funnel", subtext: `${data.openLeads} open · ${data.convertedLeads} converted · ${data.lostLeads} lost` },
        { label: "Total Customers", value: data.totalCustomers, icon: "bi-building", tone: "tone-success", subtext: "Converted & direct accounts" },
        { label: "Pending Follow-ups", value: data.pendingFollowUps, icon: "bi-calendar-check", tone: "tone-warning", subtext: "Upcoming scheduled tasks" },
        { label: "Overdue Follow-ups", value: data.overdueFollowUps, icon: "bi-exclamation-triangle", tone: data.overdueFollowUps > 0 ? "tone-danger" : "", subtext: "Requires attention" }
    ]);

    renderSalesPerformance("sales-performance-body", data.salesPerformance);
    renderLeadDistributionChart("lead-distribution-chart", "lead-distribution-empty", data.leadStatusDistribution);
    renderMonthlyTrendsChart("monthly-trends-chart", "monthly-trends-empty", data.monthlyLeadTrends);
    renderAgentPerformanceTable("agent-performance-container", data.agentPerformanceOverview, "No SalesAgent accounts exist yet.");
    renderActivitiesList("recent-activities-container", data.recentActivities, "No CRM activities recorded in this date range.");
}

function renderManagerDashboard(data) {
    renderKpiGrid("kpi-grid", [
        { label: "Team Size", value: data.teamSize, icon: "bi-people", subtext: `${data.activeSalesAgents} active SalesAgents` },
        { label: "Team Leads", value: data.totalTeamLeads, icon: "bi-funnel", subtext: `${data.openLeads} open · ${data.convertedLeads} converted` },
        { label: "Team Customers", value: data.totalTeamCustomers, icon: "bi-building", tone: "tone-success", subtext: "Assigned to your team" },
        { label: "Pending Follow-ups", value: data.pendingFollowUps, icon: "bi-calendar-check", tone: "tone-warning", subtext: `${data.overdueFollowUps} overdue` }
    ]);

    renderSalesPerformance("sales-performance-body", data.teamPerformance);
    renderLeadDistributionChart("lead-distribution-chart", "lead-distribution-empty", data.leadStatusDistribution);
    renderMonthlyTrendsChart("monthly-trends-chart", "monthly-trends-empty", data.monthlyTeamLeadTrends);
    renderAgentPerformanceTable("agent-leaderboard-container", data.agentLeaderboard, "No SalesAgents are currently assigned to your team.");
    renderFollowUpsList("upcoming-followups-container", data.upcomingTeamFollowUps, "No pending or overdue follow-ups for your team.", true);
    renderActivitiesList("recent-activities-container", data.recentTeamActivities, "No team activities recorded in this date range.");
}

function renderSalesAgentDashboard(data) {
    renderKpiGrid("kpi-grid", [
        { label: "My Total Leads", value: data.myTotalLeads, icon: "bi-funnel", subtext: `${data.myOpenLeads} open · ${data.myLostLeads} lost` },
        { label: "My Converted Leads", value: data.myConvertedLeads, icon: "bi-check2-circle", tone: "tone-success", subtext: "Leads converted" },
        { label: "My Customers", value: data.myCustomers, icon: "bi-building", subtext: "Assigned accounts" },
        { label: "Pending Follow-ups", value: data.myPendingFollowUps, icon: "bi-calendar-check", tone: "tone-warning", subtext: `${data.myOverdueFollowUps} overdue` }
    ]);

    renderSalesPerformance("sales-performance-body", data.myPerformance);
    renderLeadDistributionChart("lead-distribution-chart", "lead-distribution-empty", data.myLeadStatusDistribution);
    renderMonthlyTrendsChart("monthly-trends-chart", "monthly-trends-empty", data.myMonthlyLeadTrends);
    renderFollowUpsList("upcoming-followups-container", data.myUpcomingFollowUps, "You have no pending or overdue follow-ups.", false);
    renderActivitiesList("recent-activities-container", data.recentPersonalActivities, "No personal lead activities recorded in this date range.");
}

function renderKpiGrid(containerId, cards) {
    const container = document.getElementById(containerId);
    if (!container) {
        return;
    }

    container.replaceChildren();
    const colClass = cards.length >= 6 ? "col-12 col-sm-6 col-xl-4" : "col-12 col-sm-6 col-xl-3";

    for (const card of cards) {
        const col = document.createElement("div");
        col.className = colClass;

        const box = document.createElement("div");
        box.className = "crm-kpi-card d-flex align-items-start justify-content-between gap-3";

        const textWrap = document.createElement("div");
        const label = document.createElement("div");
        label.className = "crm-kpi-label mb-1";
        label.textContent = card.label;

        const value = document.createElement("div");
        value.className = "crm-kpi-value mb-1";
        value.textContent = String(card.value ?? 0);

        const sub = document.createElement("div");
        sub.className = "text-secondary small";
        sub.textContent = card.subtext || "";

        textWrap.append(label, value, sub);

        const iconWrap = document.createElement("div");
        iconWrap.className = `crm-kpi-icon ${card.tone || ""}`.trim();
        const icon = document.createElement("i");
        icon.className = `bi ${card.icon}`;
        icon.setAttribute("aria-hidden", "true");
        iconWrap.appendChild(icon);

        box.append(textWrap, iconWrap);
        col.appendChild(box);
        container.appendChild(col);
    }
}

function renderSalesPerformance(containerId, performance) {
    const container = document.getElementById(containerId);
    if (!container || !performance) {
        return;
    }

    const metrics = [
        { label: "Conversion Rate", value: `${Number(performance.conversionRatePercent || 0).toFixed(2)}%` },
        { label: "Converted Est. Value", value: formatCurrency(performance.convertedEstimatedValue) },
        { label: "Open Pipeline Est. Value", value: formatCurrency(performance.openEstimatedValue) },
        { label: "Open / Converted / Lost", value: `${performance.openLeadCount} / ${performance.convertedLeadCount} / ${performance.lostLeadCount}` }
    ];

    const row = document.createElement("div");
    row.className = "row g-3";

    for (const m of metrics) {
        const col = document.createElement("div");
        col.className = "col-12 col-sm-6 col-lg-3";

        const item = document.createElement("div");
        item.className = "p-3 rounded border bg-light";

        const label = document.createElement("div");
        label.className = "text-secondary small fw-semibold mb-1";
        label.textContent = m.label;

        const val = document.createElement("div");
        val.className = "h5 fw-bold mb-0";
        val.textContent = m.value;

        item.append(label, val);
        col.appendChild(item);
        row.appendChild(col);
    }

    const note = document.createElement("p");
    note.className = "text-secondary small mt-3 mb-0";
    note.textContent = performance.metricBasis || "Lead-based estimated sales metrics (not finalized deal revenue).";

    container.replaceChildren(row, note);
}

function renderAgentPerformanceTable(containerId, agents, emptyMessage) {
    const container = document.getElementById(containerId);
    if (!container) {
        return;
    }

    if (!Array.isArray(agents) || agents.length === 0) {
        container.replaceChildren(createEmptyBox(emptyMessage));
        return;
    }

    const wrapper = document.createElement("div");
    wrapper.className = "table-responsive";

    const table = document.createElement("table");
    table.className = "table table-sm align-middle mb-0";

    const thead = document.createElement("thead");
    thead.className = "table-light";
    const headRow = document.createElement("tr");
    for (const colTitle of ["Agent", "Status", "Leads", "Open", "Converted", "Pending FU", "Overdue FU", "Est. Converted Value"]) {
        const th = document.createElement("th");
        th.scope = "col";
        th.className = "small text-secondary fw-semibold";
        th.textContent = colTitle;
        headRow.appendChild(th);
    }
    thead.appendChild(headRow);

    const tbody = document.createElement("tbody");
    for (const agent of agents) {
        const tr = document.createElement("tr");

        const tdName = document.createElement("td");
        tdName.className = "fw-medium";
        tdName.textContent = agent.agentName;

        const tdStatus = document.createElement("td");
        const statusBadge = document.createElement("span");
        statusBadge.className = agent.isActive ? "badge text-bg-success" : "badge text-bg-secondary";
        statusBadge.textContent = agent.isActive ? "Active" : "Inactive";
        tdStatus.appendChild(statusBadge);

        const tdTotal = createNumericCell(agent.totalLeads);
        const tdOpen = createNumericCell(agent.openLeads);
        const tdConverted = createNumericCell(agent.convertedLeads);
        const tdPending = createNumericCell(agent.pendingFollowUps);

        const tdOverdue = document.createElement("td");
        if (agent.overdueFollowUps > 0) {
            const badge = document.createElement("span");
            badge.className = "badge text-bg-danger";
            badge.textContent = String(agent.overdueFollowUps);
            tdOverdue.appendChild(badge);
        } else {
            tdOverdue.textContent = "0";
        }

        const tdValue = document.createElement("td");
        tdValue.textContent = formatCurrency(agent.convertedEstimatedValue);

        tr.append(tdName, tdStatus, tdTotal, tdOpen, tdConverted, tdPending, tdOverdue, tdValue);
        tbody.appendChild(tr);
    }

    table.append(thead, tbody);
    wrapper.appendChild(table);
    container.replaceChildren(wrapper);
}

function renderFollowUpsList(containerId, followUps, emptyMessage, showAgentName) {
    const container = document.getElementById(containerId);
    if (!container) {
        return;
    }

    if (!Array.isArray(followUps) || followUps.length === 0) {
        container.replaceChildren(createEmptyBox(emptyMessage));
        return;
    }

    const list = document.createElement("div");
    for (const fu of followUps) {
        const row = document.createElement("div");
        row.className = "crm-activity-item d-flex flex-wrap align-items-start justify-content-between gap-2";

        const left = document.createElement("div");
        const title = document.createElement("div");
        title.className = "fw-semibold small";
        title.textContent = fu.title;

        const meta = document.createElement("div");
        meta.className = "text-secondary small";
        meta.textContent = showAgentName
            ? `${fu.leadName} · ${fu.type} · Agent: ${fu.assignedAgentName}`
            : `${fu.leadName} · ${fu.type}`;

        left.append(title, meta);

        const right = document.createElement("div");
        right.className = "text-end";

        const badge = document.createElement("span");
        badge.className = fu.isOverdue ? "badge text-bg-danger d-block mb-1" : "badge text-bg-warning d-block mb-1";
        badge.textContent = fu.isOverdue ? "Overdue" : "Pending";

        const when = document.createElement("span");
        when.className = "text-secondary small";
        when.textContent = formatDateTime(fu.scheduledAtUtc);

        right.append(badge, when);
        row.append(left, right);
        list.appendChild(row);
    }

    container.replaceChildren(list);
}

function renderActivitiesList(containerId, activities, emptyMessage) {
    const container = document.getElementById(containerId);
    if (!container) {
        return;
    }

    if (!Array.isArray(activities) || activities.length === 0) {
        container.replaceChildren(createEmptyBox(emptyMessage));
        return;
    }

    const list = document.createElement("div");
    for (const act of activities) {
        const row = document.createElement("div");
        row.className = "crm-activity-item d-flex flex-wrap align-items-start justify-content-between gap-2";

        const left = document.createElement("div");
        const subject = document.createElement("div");
        subject.className = "fw-semibold small";
        subject.textContent = act.subject;

        const meta = document.createElement("div");
        meta.className = "text-secondary small";
        meta.textContent = `${act.leadName} · ${act.type} · By ${act.performedByName}`;

        left.append(subject, meta);

        const when = document.createElement("div");
        when.className = "text-secondary small";
        when.textContent = formatDateTime(act.occurredAtUtc);

        row.append(left, when);
        list.appendChild(row);
    }

    container.replaceChildren(list);
}

function createNumericCell(val) {
    const td = document.createElement("td");
    td.textContent = String(val ?? 0);
    return td;
}

function createEmptyBox(message) {
    const div = document.createElement("div");
    div.className = "crm-list-empty";
    div.textContent = message;
    return div;
}

function formatCurrency(value) {
    return currencyFormatter.format(Number(value) || 0);
}

function formatDateTime(utcIso) {
    try {
        return dateTimeFormatter.format(new Date(utcIso));
    } catch {
        return String(utcIso);
    }
}
