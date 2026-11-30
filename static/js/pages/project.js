import { ROUTES } from "@shared/constants/routes.js";
import { getProject, resolveTeamApplication } from "../api/teams-api.js";
import { $, createLink, plural, textElement } from "@shared/dom.js";
import { APPLICATION_STATUSES } from "@shared/constants/applications.js";
import { isValidSocialLink } from "@shared/social-links.js";
import { clearError, showError } from "@shared/ui.js";
import { formatDate } from "./profile/render.js";

const teamId = window.location.pathname.split("/").filter(Boolean).at(-1);
const project = $("project");
const loading = $("loading");
const error = $("project-error");
const status = $("project-status");
const retry = $("retry");
const applications = $("applications");
const applicationFilter = $("application-filter");
const positionFilter = $("position-filter");
let currentProject = null;
let deciding = false;

function selectSection() {
    if (!currentProject) {
        return;
    }
    const requested = window.location.hash.slice(1);
    const selected =
        requested === "positions" ||
        (requested === "applications" &&
            currentProject.incomingApplications !== null)
            ? requested
            : "team";
    for (const section of project.querySelectorAll("section")) {
        section.hidden = section.id !== selected;
    }
    for (const link of project.querySelectorAll("nav a")) {
        link.setAttribute("aria-current", link.hash === `#${selected}` ? "location" : "false");
    }
}

function renderContacts(contacts, email) {
    const container = textElement("div", "", "project-contacts");
    for (const { network, url } of contacts) {
        if (!isValidSocialLink(url)) {
            continue;
        }
        const link = createLink(network, url);
        link.target = "_blank";
        link.rel = "noopener noreferrer";
        container.append(link);
    }
    if (email) {
        container.append(
            createLink(email, `mailto:${encodeURIComponent(email)}`),
        );
    }
    if (!container.childElementCount) {
        container.append(
            textElement("p", "No contact links added.", "project-muted"),
        );
    }
    return container;
}

function renderMember(member) {
    const item = document.createElement("li");
    const heading = textElement("div", "", "project-card-meta");
    heading.append(
        textElement("h3", member.name),
        textElement("span", member.role, "project-badge"),
    );
    item.append(
        heading,
        textElement(
            "p",
            member.positions.join(" · ") || "No position assigned",
            "project-muted",
        ),
        textElement(
            "p",
            member.skills.join(" · ") || "No skills listed",
            "project-muted",
        ),
        renderContacts(member.contacts),
    );
    return item;
}

function renderPosition(position) {
    const item = document.createElement("li");
    const heading = textElement("div", "", "project-card-meta");
    heading.append(
        textElement("h3", position.title),
        textElement("span", position.status, "project-badge"),
    );
    item.append(heading);
    if (position.memberName) {
        item.append(
            textElement(
                "p",
                `Assigned to ${position.memberName}`,
                "project-muted",
            ),
        );
    }
    if (position.description) {
        item.append(
            textElement("p", position.description, "project-description"),
        );
    }
    const skills = document.createElement("ul");
    for (const { name, requiredLevel, importance } of position.skills) {
        skills.append(
            textElement(
                "li",
                `${name} · Level: ${requiredLevel}/3 · Importance: ${importance}/3`,
            ),
        );
    }
    item.append(
        skills.childElementCount
            ? skills
            : textElement("p", "No skill requirements", "project-muted"),
    );
    return item;
}

function renderSkillMatch({ percent, skills }) {
    if (percent === null) {
        return textElement("p", "No skill requirements", "project-muted");
    }
    const details = document.createElement("details");
    details.className = "project-skill-match";
    const summary = textElement(
        "summary",
        `${Math.round(percent)}% skill match`,
    );
    const list = document.createElement("ul");
    for (const { name, candidateLevel, requiredLevel, importance } of skills) {
        const level =
            candidateLevel === null ? "not listed" : `${candidateLevel}/3`;
        list.append(
            textElement(
                "li",
                `${name} · Candidate: ${level} · Required: ${requiredLevel}/3 · Importance: ${importance}/3`,
            ),
        );
    }
    details.append(summary, list);
    return details;
}

function decisionButton(application, decision, label) {
    const button = textElement(
        "button",
        label,
        decision === "accept" ? "btn btn-primary" : "btn btn-link",
    );
    button.type = "button";
    button.disabled = deciding;
    button.addEventListener("click", () =>
        decide(application, decision, button),
    );
    return button;
}

function renderApplication(application) {
    const item = document.createElement("li");
    const heading = textElement("h3", application.applicantName);
    item.append(
        heading,
        textElement(
            "p",
            `${application.position} · ${formatDate(application.createdAt)}`,
            "project-muted",
        ),
        textElement(
            "p",
            APPLICATION_STATUSES[application.status] ?? application.status,
            "project-badge",
        ),
        renderContacts(application.contacts, application.applicantEmail),
    );
    if (application.resolutionReason) {
        item.append(
            textElement(
                "p",
                application.resolutionReason,
                "project-description",
            ),
        );
    }
    if (application.coverLetter) {
        item.append(
            textElement("p", application.coverLetter, "project-description"),
        );
    }
    item.append(renderSkillMatch(application.match));
    if (application.status === "pending") {
        const actions = textElement("div", "", "project-application-actions");
        if (application.canAccept) {
            actions.append(decisionButton(application, "accept", "Accept"));
        } else {
            item.append(
                textElement(
                    "p",
                    "This position is no longer available for acceptance.",
                    "project-muted",
                ),
            );
        }
        actions.append(decisionButton(application, "reject", "Reject"));
        item.append(actions);
    }
    return item;
}

function renderApplications() {
    const incoming = currentProject?.incomingApplications;
    if (!incoming) {
        applications.replaceChildren();
        return;
    }
    const filtered = incoming.filter(
        (application) =>
            (applicationFilter.value === "all" ||
                application.status === applicationFilter.value) &&
            (!positionFilter.value ||
                application.position === positionFilter.value),
    );
    applications.replaceChildren(...filtered.map(renderApplication));
    $("application-summary").textContent = filtered.length
        ? plural(filtered.length, "application", "applications")
        : "No applications match these filters.";
}

function renderProject(data) {
    currentProject = data;
    const { summary: team, members, positions, incomingApplications } = data;
    document.title = `${team.name} — skill_issue`;
    $("project-name").textContent = team.name;
    $("project-meta").textContent =
        `${team.role} · ${team.status} · ${plural(team.memberCount, "member", "members")}`;
    $("project-description").textContent = team.description;
    $("member-count").textContent = members.length;
    $("position-count").textContent = positions.length;
    $("application-count").textContent = team.pendingApplicationCount;
    project.querySelector('a[href="#applications"]').hidden =
        incomingApplications === null;
    $("members").replaceChildren(...members.map(renderMember));
    $("positions").replaceChildren(...positions.map(renderPosition));
    if (!positions.length) {
        $("positions").append(
            textElement("li", "No positions listed.", "project-muted"),
        );
    }
    const selectedPosition = positionFilter.value;
    const allPositions = positionFilter.firstElementChild;
    positionFilter.replaceChildren(allPositions);
    for (const title of new Set(
        (incomingApplications ?? []).map((application) => application.position),
    )) {
        const option = textElement("option", title);
        option.value = title;
        positionFilter.append(option);
    }
    positionFilter.value = selectedPosition;
    if (positionFilter.selectedIndex < 0) {
        positionFilter.value = "";
    }
    renderApplications();
    project.hidden = false;
    selectSection();
}

function handleError(cause) {
    if (cause.status === 401) {
        project.hidden = true;
        window.location.replace(ROUTES.pages.signIn);
        return;
    }
    if (cause.status === 404 || cause.status === 403) {
        currentProject = null;
        project.hidden = true;
        project
            .querySelectorAll("ul")
            .forEach((list) => list.replaceChildren());
        $("project-name").textContent = "Project unavailable";
        document.title = "Project unavailable — skill_issue";
    }
    showError(error, cause.message);
    retry.hidden = false;
}

async function loadProject() {
    clearError(error);
    retry.hidden = true;
    loading.hidden = false;
    try {
        renderProject(await getProject(teamId));
    } catch (cause) {
        project.hidden = true;
        currentProject = null;
        handleError(cause);
    } finally {
        loading.hidden = true;
    }
}

async function decide(application, decision, trigger) {
    if (deciding) {
        return;
    }
    deciding = true;
    applicationFilter.disabled = true;
    positionFilter.disabled = true;
    clearError(error);
    status.textContent = "";
    for (const button of applications.querySelectorAll("button")) {
        button.disabled = true;
    }
    try {
        await resolveTeamApplication(teamId, application.id, decision);
        trigger.closest(".project-application-actions").remove();
        status.textContent =
            decision === "accept"
                ? "Application accepted."
                : "Application rejected.";
        await loadProject();
    } catch (cause) {
        if (cause.status === 409 || cause.status === 404) {
            await loadProject();
            showError(error, cause.message);
        } else {
            handleError(cause);
        }
    } finally {
        deciding = false;
        applicationFilter.disabled = false;
        positionFilter.disabled = false;
        for (const button of applications.querySelectorAll("button")) {
            button.disabled = false;
        }
    }
}

retry.addEventListener("click", loadProject);
applicationFilter.addEventListener("change", renderApplications);
positionFilter.addEventListener("change", renderApplications);
window.addEventListener("hashchange", selectSection);
loadProject();
