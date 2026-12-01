import { ROUTES } from "@shared/constants/routes.js";
import { HttpError } from "@shared/http.js";
import { ERROR_MESSAGES } from "@shared/constants/error-messages.js";
import { api } from "./client.js";

export function signUp(data) {
    return api.post(ROUTES.api.signUp, data);
}

export function signIn(data) {
    return api.post(ROUTES.api.signIn, data);
}

export function signOut() {
    return api.post(ROUTES.api.signOut);
}

export async function getCurrentUser(options) {
    try {
        const { data: user } = await api.get(ROUTES.api.currentUser, options);
        if (typeof user?.fullName !== "string") {
            throw new Error(ERROR_MESSAGES.requestFailed);
        }
        return user;
    } catch (error) {
        if (error instanceof HttpError && error.status === 401) {
            return null;
        }
        throw error;
    }
}

export async function getProfile(options) {
    const { data } = await api.get(ROUTES.api.profile, options);
    return data;
}

export function saveSocialLinks(links) {
    return api.post(ROUTES.api.socialLinks, links);
}

export function saveSkills(skills) {
    return api.post(ROUTES.api.skills, skills);
}
