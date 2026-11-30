import { ROUTES } from "@shared/constants/routes.js";
import { api } from "./client.js";

export async function getTeamCatalog() {
    const { data } = await api.get(ROUTES.api.teamCatalog);
    return data;
}

export async function getMyProjects() {
    const { data } = await api.get(ROUTES.api.myProjects);
    return data;
}

export async function getProject(teamId) {
    const { data } = await api.get(ROUTES.api.project(teamId));
    return data;
}

export async function searchProjects(skillIds, before) {
    const { data } = await api.post(ROUTES.api.searchProjects, {
        skillIds,
        before,
    });
    return data;
}

export async function createTeam(request) {
    const { data } = await api.post(ROUTES.api.createTeam, request);
    return data;
}

export async function suggestTeam(project) {
    const { data } = await api.post(ROUTES.api.suggestTeam, project);
    return data;
}

export async function getProjectRecommendations() {
    const { data } = await api.get(ROUTES.api.projectRecommendations);
    return data;
}

export async function explainProjectMatch(positionId) {
    const { data } = await api.post(ROUTES.api.explainProjectMatch(positionId));
    return data.explanation;
}

export async function applyToTeam(teamId, request) {
    const { data } = await api.post(
        ROUTES.api.teamApplications(teamId),
        request,
    );
    return data;
}

export async function resolveTeamApplication(teamId, applicationId, decision) {
    const { data } = await api.post(
        ROUTES.api.teamApplication(teamId, applicationId),
        { decision },
    );
    return data;
}
