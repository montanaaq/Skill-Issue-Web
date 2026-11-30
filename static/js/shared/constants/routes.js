export const ROUTES = {
    pages: {
        home: "/",
        signIn: "/signin",
        registeredSignIn: "/signin?registered=1",
        profile: "/profile",
        projects: "/projects",
        myProjects: "/my-projects",
        project: (teamId) => `${ROUTES.pages.myProjects}/${teamId}`,
        projectApplications: (teamId) =>
            `${ROUTES.pages.project(teamId)}#applications`,
    },
    api: {
        baseURL: "/api",
        signUp: "/user/signup",
        signIn: "/user/signin",
        signOut: "/user/signout",
        currentUser: "/user/me",
        profile: "/user/profile",
        socialLinks: "/user/social-links",
        skills: "/user/skills",
        adminCatalog: "/admin/catalog",
        adminCatalogItem: (kind, id) =>
            `${ROUTES.api.adminCatalog}/${kind}/${id}`,
        teamCatalog: "/teams/catalog",
        myProjects: "/teams/mine",
        project: (teamId) => `/teams/${teamId}`,
        candidateSuggestion: (teamId, positionId) =>
            `${ROUTES.api.project(teamId)}/positions/${positionId}/candidate-suggestion`,
        searchProjects: "/teams/search",
        createTeam: "/teams",
        suggestTeam: "/teams/suggest",
        projectRecommendations: "/teams/recommendations",
        explainProjectMatch: (positionId) =>
            `${ROUTES.api.projectRecommendations}/${positionId}/explanation`,
        teamApplications: (teamId) =>
            `${ROUTES.api.project(teamId)}/applications`,
        teamApplication: (teamId, applicationId) =>
            `${ROUTES.api.teamApplications(teamId)}/${applicationId}`,
    },
};
