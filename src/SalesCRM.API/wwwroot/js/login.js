import { login, restoreSession } from "./auth.js";

const form = document.getElementById("login-form");
const emailInput = document.getElementById("email-input");
const passwordInput = document.getElementById("password-input");
const togglePasswordBtn = document.getElementById("toggle-password-btn");
const togglePasswordIcon = document.getElementById("toggle-password-icon");
const submitBtn = document.getElementById("login-submit-btn");
const submitSpinner = document.getElementById("login-spinner");
const submitLabel = document.getElementById("login-btn-label");
const alertBox = document.getElementById("login-alert");
const infoBanner = document.getElementById("login-info-banner");
const emailFeedback = document.getElementById("email-feedback");
const passwordFeedback = document.getElementById("password-feedback");

async function initLoginPage() {
    showSessionReasonBanner();

    try {
        const existingUser = await restoreSession();
        if (existingUser) {
            window.location.replace("/dashboard.html");
            return;
        }
    } catch {
        // Ignore transient restore errors on login screen; user can sign in manually.
    }
}

function showSessionReasonBanner() {
    const params = new URLSearchParams(window.location.search);
    const reason = params.get("reason");
    if (!infoBanner) {
        return;
    }

    if (reason === "logged_out") {
        infoBanner.textContent = "You have been signed out securely.";
        infoBanner.classList.remove("d-none");
    } else if (reason === "session_expired") {
        infoBanner.textContent = "Your session expired. Please sign in again.";
        infoBanner.classList.remove("d-none");
    }
}

togglePasswordBtn.addEventListener("click", () => {
    const isHidden = passwordInput.type === "password";
    passwordInput.type = isHidden ? "text" : "password";
    togglePasswordBtn.setAttribute("aria-pressed", String(isHidden));
    togglePasswordBtn.setAttribute("aria-label", isHidden ? "Hide password" : "Show password");
    togglePasswordIcon.className = isHidden ? "bi bi-eye-slash" : "bi bi-eye";
});

form.addEventListener("submit", async (event) => {
    event.preventDefault();
    clearAlerts();

    const email = emailInput.value.trim();
    const password = passwordInput.value;

    let valid = true;
    if (!email || !isValidEmail(email)) {
        emailInput.classList.add("is-invalid");
        emailFeedback.textContent = "Please enter a valid work email address.";
        valid = false;
    } else {
        emailInput.classList.remove("is-invalid");
    }

    if (!password) {
        passwordInput.classList.add("is-invalid");
        passwordFeedback.textContent = "Please enter your password.";
        valid = false;
    } else {
        passwordInput.classList.remove("is-invalid");
    }

    if (!valid) {
        return;
    }

    setLoading(true);
    try {
        await login(email, password);
        window.location.replace("/dashboard.html");
    } catch (error) {
        showErrorAlert(error?.detail || "Invalid email or password.");
    } finally {
        setLoading(false);
    }
});

emailInput.addEventListener("input", () => {
    emailInput.classList.remove("is-invalid");
    clearAlerts();
});

passwordInput.addEventListener("input", () => {
    passwordInput.classList.remove("is-invalid");
    clearAlerts();
});

function setLoading(isLoading) {
    submitBtn.disabled = isLoading;
    emailInput.disabled = isLoading;
    passwordInput.disabled = isLoading;
    togglePasswordBtn.disabled = isLoading;
    submitSpinner.classList.toggle("d-none", !isLoading);
    submitLabel.textContent = isLoading ? "Signing in..." : "Sign In";
}

function showErrorAlert(message) {
    alertBox.textContent = message;
    alertBox.classList.remove("d-none");
}

function clearAlerts() {
    alertBox.classList.add("d-none");
    alertBox.textContent = "";
    if (infoBanner) {
        infoBanner.classList.add("d-none");
    }
}

function isValidEmail(value) {
    return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value);
}

initLoginPage();
