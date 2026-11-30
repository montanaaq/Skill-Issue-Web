import { ROUTES } from "@shared/constants/routes.js";
import { getMyProjects } from "../api/teams-api.js";
import { $, createLink, plural, textElement } from "@shared/dom.js";
import { createQuery } from "@shared/query.js";

const projects = $("profile-teams");
const loading = $("loading");
const error = $("project-error");
const retry = $("retry");

function projectCard(team) {
    const item = document.createElement("li");
    item.className = "my-project-card";
    const meta = textElement("div", "", "project-card-meta");
    meta.append(
        textElement("span", team.role, "project-badge"),
        textElement("span", team.status, "project-muted"),
    );
    const heading = document.createElement("h2");
    heading.append(createLink(team.name, ROUTES.pages.project(team.id)));
    const actions = textElement("div", "", "project-card-actions");
    actions.append(createLink("Open project", ROUTES.pages.project(team.id)));
    if (team.role === "Captain") {
        const pending = team.pendingApplicationCount;
        actions.append(
            createLink(
                pending
                    ? plural(
                          pending,
                          "pending application",
                          "pending applications",
                      )
                    : "View applications",
                ROUTES.pages.projectApplications(team.id),
            ),
        );
    }
    item.append(
        meta,
        heading,
        textElement("p", team.description, "project-card-description"),
        textElement(
            "p",
            [
                plural(team.memberCount, "member", "members"),
                team.status === "Active"
                    ? plural(
                          team.openPositionCount,
                          "open position",
                          "open positions",
                      )
                    : "Recruitment closed",
            ].join(" · "),
            "project-muted",
        ),
    );
    if (team.positions.length) {
        item.append(
            textElement(
                "p",
                `Your positions: ${team.positions.join(" · ")}`,
                "project-muted",
            ),
        );
    }
    item.append(actions);
    return item;
}

createQuery(getMyProjects, {
    elements: { loading, error, retry },
    onSuccess(teams) {
        projects.replaceChildren(...teams.map(projectCard));
        $("team-count").textContent = teams.length;
        $("empty").hidden = teams.length !== 0;
    },
    onError(cause) {
        if (cause.status === 401) {
            window.location.replace(ROUTES.pages.signIn);
        }
    },
});
