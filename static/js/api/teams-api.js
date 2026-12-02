import { ROUTES } from "@shared/constants/routes.js";
import { api } from "./client.js";

export async function getTeamCatalog(options) {
    const { data } = await api.get(ROUTES.api.teamCatalog, options);
    return data;
}

export async function getMyProjects(options) {
    const { data } = await api.get(ROUTES.api.myProjects, options);
    return data;
}

export async function getProject(teamId, options) {
    const { data } = await api.get(ROUTES.api.project(teamId), options);
    return data;
}

export async function suggestCandidate(teamId, positionId, options) {
    const { data } = await api.post(
        ROUTES.api.candidateSuggestion(teamId, positionId),
        undefined,
        options,
    );
    return data;
}

export async function searchProjects(skillIds, before, pageSize, options) {
    const { data } = await api.post(
        `${ROUTES.api.searchProjects}?${new URLSearchParams({ pageSize })}`,
        { skillIds, before },
        options,
    );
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

export async function getProjectRecommendations(limit, options) {
    const { data } = await api.get(
        `${ROUTES.api.projectRecommendations}?${new URLSearchParams({ limit })}`,
        options,
    );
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
