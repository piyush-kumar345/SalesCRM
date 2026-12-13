export class ApiError extends Error {
    constructor(status, title, detail, validationErrors = null) {
        super(detail || title || "Request failed.");
        this.name = "ApiError";
        this.status = status;
        this.title = title;
        this.detail = detail;
        this.validationErrors = validationErrors;
    }
}

let inMemoryAccessToken = null;
let inFlightRefreshPromise = null;
let unauthorizedHandler = null;
let forbiddenHandler = null;

const AUTH_NO_RETRY_PATHS = new Set([
    "/api/v1/auth/login",
    "/api/v1/auth/refresh",
    "/api/v1/auth/logout"
]);

export function setAccessToken(token) {
    inMemoryAccessToken = typeof token === "string" && token.length > 0 ? token : null;
}

export function getAccessToken() {
    return inMemoryAccessToken;
}

export function clearAccessToken() {
    inMemoryAccessToken = null;
}

export function registerAuthCallbacks({ onUnauthorized, onForbidden }) {
    unauthorizedHandler = typeof onUnauthorized === "function" ? onUnauthorized : null;
    forbiddenHandler = typeof onForbidden === "function" ? onForbidden : null;
}

export async function refreshAccessTokenSingleFlight() {
    if (inFlightRefreshPromise) {
        return inFlightRefreshPromise;
    }

    inFlightRefreshPromise = (async () => {
        const response = await fetch("/api/v1/auth/refresh", {
            method: "POST",
            credentials: "same-origin",
            headers: {
                "Accept": "application/problem+json, application/json"
            }
        });

        if (!response.ok) {
            clearAccessToken();
            throw await buildApiError(response);
        }

        const payload = await response.json();
        setAccessToken(payload.accessToken);
        return payload;
    })();

    try {
        return await inFlightRefreshPromise;
    } finally {
        inFlightRefreshPromise = null;
    }
}

export async function apiFetch(url, options = {}) {
    const {
        method = "GET",
        body = undefined,
        headers = {},
        skipAuthRetry = false
    } = options;

    const requestHeaders = new Headers(headers);
    requestHeaders.set("Accept", "application/problem+json, application/json");

    let requestBody = body;
    if (body !== undefined && body !== null && !(body instanceof FormData) && typeof body !== "string") {
        requestHeaders.set("Content-Type", "application/json");
        requestBody = JSON.stringify(body);
    }

    if (inMemoryAccessToken) {
        requestHeaders.set("Authorization", `Bearer ${inMemoryAccessToken}`);
    }

    const response = await fetch(url, {
        method,
        credentials: "same-origin",
        headers: requestHeaders,
        body: requestBody
    });

    if (response.status === 401 && !skipAuthRetry && !AUTH_NO_RETRY_PATHS.has(url)) {
        try {
            await refreshAccessTokenSingleFlight();
            return await apiFetch(url, { ...options, skipAuthRetry: true });
        } catch (refreshError) {
            clearAccessToken();
            if (unauthorizedHandler) {
                unauthorizedHandler();
            }
            throw refreshError;
        }
    }

    if (response.status === 403) {
        if (forbiddenHandler) {
            forbiddenHandler();
        }
        throw await buildApiError(response);
    }

    if (!response.ok) {
        if (response.status === 401 && url !== "/api/v1/auth/login" && unauthorizedHandler && !AUTH_NO_RETRY_PATHS.has(url)) {
            clearAccessToken();
            unauthorizedHandler();
        }
        throw await buildApiError(response);
    }

    if (response.status === 204) {
        return null;
    }

    const contentType = response.headers.get("Content-Type") || "";
    if (contentType.includes("application/json")) {
        return await response.json();
    }

    return await response.text();
}

async function buildApiError(response) {
    let title = `Request failed (${response.status})`;
    let detail = "An unexpected error occurred. Please try again.";
    let validationErrors = null;

    try {
        const contentType = response.headers.get("Content-Type") || "";
        if (contentType.includes("json")) {
            const problem = await response.json();
            if (problem && typeof problem === "object") {
                title = problem.title || title;
                detail = problem.detail || title;
                if (problem.errors && typeof problem.errors === "object") {
                    validationErrors = problem.errors;
                }
            }
        }
    } catch {
        // Keep safe generic fallback message when error body is empty or non-JSON.
    }

    if (response.status === 429 && detail === "An unexpected error occurred. Please try again.") {
        detail = "Too many attempts. Please wait a moment and try again.";
    }

    return new ApiError(response.status, title, detail, validationErrors);
}
