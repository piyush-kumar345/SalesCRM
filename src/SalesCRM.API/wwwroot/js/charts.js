const activeCharts = new Map();

const STATUS_COLORS = [
    "#2563eb", // New
    "#0891b2", // Contacted
    "#7c3aed", // Qualified
    "#d97706", // Proposal
    "#4f46e5", // Negotiation
    "#059669", // Converted
    "#dc2626"  // Lost
];

export function destroyAllCharts() {
    for (const chart of activeCharts.values()) {
        chart.destroy();
    }
    activeCharts.clear();
}

export function renderLeadDistributionChart(canvasId, emptyStateId, distribution) {
    destroyChart(canvasId);

    const canvas = document.getElementById(canvasId);
    const emptyEl = document.getElementById(emptyStateId);
    if (!canvas || !emptyEl) {
        return;
    }

    const items = Array.isArray(distribution) ? distribution : [];
    const total = items.reduce((sum, item) => sum + (Number(item.count) || 0), 0);

    if (total === 0 || typeof window.Chart !== "function") {
        canvas.classList.add("d-none");
        emptyEl.classList.remove("d-none");
        return;
    }

    emptyEl.classList.add("d-none");
    canvas.classList.remove("d-none");

    const chart = new window.Chart(canvas, {
        type: "doughnut",
        data: {
            labels: items.map((i) => i.status),
            datasets: [
                {
                    data: items.map((i) => i.count),
                    backgroundColor: STATUS_COLORS.slice(0, items.length),
                    borderColor: "#ffffff",
                    borderWidth: 2
                }
            ]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            cutout: "62%",
            plugins: {
                legend: {
                    position: "bottom",
                    labels: {
                        boxWidth: 12,
                        padding: 14,
                        color: "#334155",
                        font: { size: 12 }
                    }
                }
            }
        }
    });

    activeCharts.set(canvasId, chart);
}

export function renderMonthlyTrendsChart(canvasId, emptyStateId, trends) {
    destroyChart(canvasId);

    const canvas = document.getElementById(canvasId);
    const emptyEl = document.getElementById(emptyStateId);
    if (!canvas || !emptyEl) {
        return;
    }

    const items = Array.isArray(trends) ? trends : [];
    const total = items.reduce((sum, item) => sum + (Number(item.leadCount) || 0), 0);

    if (total === 0 || typeof window.Chart !== "function") {
        canvas.classList.add("d-none");
        emptyEl.classList.remove("d-none");
        return;
    }

    emptyEl.classList.add("d-none");
    canvas.classList.remove("d-none");

    const chart = new window.Chart(canvas, {
        type: "bar",
        data: {
            labels: items.map((i) => i.label),
            datasets: [
                {
                    label: "Total Leads",
                    data: items.map((i) => i.leadCount),
                    backgroundColor: "rgba(37, 99, 235, 0.82)",
                    borderRadius: 4
                },
                {
                    label: "Converted Leads",
                    data: items.map((i) => i.convertedCount),
                    backgroundColor: "rgba(5, 150, 105, 0.85)",
                    borderRadius: 4
                }
            ]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            scales: {
                y: {
                    beginAtZero: true,
                    ticks: {
                        precision: 0,
                        color: "#475569"
                    },
                    grid: {
                        color: "#e2e8f0"
                    }
                },
                x: {
                    ticks: {
                        color: "#475569"
                    },
                    grid: {
                        display: false
                    }
                }
            },
            plugins: {
                legend: {
                    position: "bottom",
                    labels: {
                        boxWidth: 12,
                        padding: 14,
                        color: "#334155",
                        font: { size: 12 }
                    }
                }
            }
        }
    });

    activeCharts.set(canvasId, chart);
}

function destroyChart(canvasId) {
    const existing = activeCharts.get(canvasId);
    if (existing) {
        existing.destroy();
        activeCharts.delete(canvasId);
    }
}
