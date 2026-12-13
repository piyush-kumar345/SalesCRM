import {
    apiFetch,
    clearAccessToken,
    refreshAccessTokenSingleFlight,
    setAccessToken
} from "./api.js";

let currentUser = null;

export function getCurrentUser() {
    return currentUser;
}

export function getPrimaryRole() {
    if (!currentUser || !Array.isArray(currentUser.roles) || currentUser.roles.length === 0) {
        return null;
    }
    return currentUser.roles[0];
}

export function clearAuthState() {
    clearAccessToken();
    currentUser = null;
}

export async function fetchCurrentUserProfile() {
    const profile = await apiFetch("/api/v1/auth/me", { method: "GET" });
    currentUser = profile;
    return profile;
}

export async function login(email, password) {
    const authPayload = await apiFetch("/api/v1/auth/login", {
        method: "POST",
        body: { email, password },
        skipAuthRetry: true
    });

    setAccessToken(authPayload.accessToken);

    try {
        return await fetchCurrentUserProfile();
    } catch (error) {
        clearAuthState();
        throw error;
    }
}

export async function restoreSession() {
    try {
        await refreshAccessTokenSingleFlight();
        return await fetchCurrentUserProfile();
    } catch (error) {
        clearAuthState();
        if (error && error.status === 401) {
            return null;
        }
        throw error;
    }
}

export async function logout() {
    try {
        await apiFetch("/api/v1/auth/logout", {
            method: "POST",
            skipAuthRetry: true
        });
    } catch {
        // Always clear client memory state and redirect even if token already expired.
    } finally {
        clearAuthState();
        window.location.replace("/login.html?reason=logged_out");
    }
}
