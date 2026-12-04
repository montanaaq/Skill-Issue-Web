CREATE OR REPLACE FUNCTION public.get_my_projects(viewer_id INTEGER) RETURNS JSONB LANGUAGE sql STABLE AS $$ WITH viewer_teams AS (
        SELECT t.id,
            t.name,
            t.description,
            t.captain_id,
            t.closed_at,
            m.id AS membership_id
        FROM public.team_members m
            JOIN public.teams t ON t.id = m.team_id
        WHERE m.user_id = viewer_id
            AND m.left_at IS NULL
            AND t.deleted_at IS NULL
    ),
    projects AS (
        SELECT t.id,
            t.name,
            t.description,
            CASE
                WHEN t.captain_id = viewer_id THEN 'Captain'
                ELSE 'Member'
            END AS role,
            CASE
                WHEN t.closed_at IS NULL THEN 'Active'
                ELSE 'Closed'
            END AS status,
            (
                SELECT count(*)
                FROM public.team_members m
                WHERE m.team_id = t.id
                    AND m.left_at IS NULL
            ) AS "memberCount",
            ARRAY(
                SELECT mp.position_title_at_assignment
                FROM public.team_member_positions mp
                WHERE mp.membership_id = t.membership_id
                    AND mp.ended_at IS NULL
                ORDER BY mp.id
            ) AS positions,
            (
                SELECT count(*)
                FROM public.team_positions p
                WHERE p.team_id = t.id
                    AND p.is_open
                    AND p.deleted_at IS NULL
            ) AS "openPositionCount",
            CASE
                WHEN t.captain_id = viewer_id THEN (
                    SELECT count(*)
                    FROM public.applications a
                        JOIN public.team_positions p ON p.id = a.position_id
                    WHERE p.team_id = t.id
                        AND a.status = 'pending'
                )
                ELSE 0
            END AS "pendingApplicationCount"
        FROM viewer_teams t
    )
SELECT COALESCE(
        jsonb_agg(
            to_jsonb(projects)
            ORDER BY name,
                id
        ),
        '[]'::JSONB
    )
FROM projects;
$$;
CREATE OR REPLACE FUNCTION public.get_project(
    requested_team_id INTEGER,
    viewer_id INTEGER
) RETURNS JSONB LANGUAGE sql STABLE AS $$
WITH project_data AS (
    SELECT project.value AS project,
        t.captain_id,
        t.closed_at
    FROM jsonb_array_elements(public.get_my_projects(viewer_id)) AS project(value)
        JOIN public.teams t ON t.id = (project.value ->> 'id')::INTEGER
    WHERE t.id = requested_team_id
), details AS (
    SELECT w.project AS summary,
        (
            SELECT COALESCE(jsonb_agg(to_jsonb(member) ORDER BY member.role, member.name, member.id), '[]'::JSONB)
            FROM (
                SELECT m.id,
                    u.full_name AS name,
                    CASE WHEN u.id = w.captain_id THEN 'Captain' ELSE 'Member' END AS role,
                    ARRAY(
                        SELECT mp.position_title_at_assignment
                        FROM public.team_member_positions mp
                        WHERE mp.membership_id = m.id AND mp.ended_at IS NULL
                        ORDER BY mp.id
                    ) AS positions,
                    ARRAY(
                        SELECT s.name
                        FROM public.user_skills us
                            JOIN public.skills s ON s.id = us.skill_id AND s.is_active
                            JOIN public.skill_categories c ON c.id = s.category_id AND c.is_active
                        WHERE us.user_id = u.id
                        ORDER BY s.name, s.id
                    ) AS skills,
                    (
                        SELECT COALESCE(jsonb_agg(jsonb_build_object('network', l.network, 'url', l.url) ORDER BY l.id), '[]'::JSONB)
                        FROM public.user_social_links l
                        WHERE l.user_id = u.id
                    ) AS contacts
                FROM public.team_members m
                    JOIN public.users u ON u.id = m.user_id
                WHERE m.team_id = requested_team_id AND m.left_at IS NULL
            ) member
        ) AS members,
        (
            SELECT COALESCE(jsonb_agg(to_jsonb(team_position) ORDER BY team_position.id), '[]'::JSONB)
            FROM (
                SELECT p.id,
                    p.title,
                    p.description,
                    CASE
                        WHEN assigned.id IS NOT NULL THEN 'Filled'
                        WHEN p.is_open AND w.closed_at IS NULL THEN 'Open'
                        ELSE 'Closed'
                    END AS status,
                    u.full_name AS "memberName",
                    (
                        SELECT COALESCE(jsonb_agg(jsonb_build_object(
                            'name', s.name,
                            'requiredLevel', r.required_level,
                            'importance', r.importance
                        ) ORDER BY r.importance DESC, s.name, s.id), '[]'::JSONB)
                        FROM public.position_required_skills r
                            JOIN public.skills s ON s.id = r.skill_id AND s.is_active
                            JOIN public.skill_categories c ON c.id = s.category_id AND c.is_active
                        WHERE r.position_id = p.id
                    ) AS skills
                FROM public.team_positions p
                    LEFT JOIN public.team_member_positions assigned ON assigned.position_id = p.id AND assigned.ended_at IS NULL
                    LEFT JOIN public.team_members m ON m.id = assigned.membership_id AND m.left_at IS NULL
                    LEFT JOIN public.users u ON u.id = m.user_id
                WHERE p.team_id = requested_team_id AND p.deleted_at IS NULL
            ) team_position
        ) AS positions,
        CASE WHEN w.captain_id = viewer_id THEN (
            SELECT COALESCE(jsonb_agg(to_jsonb(applicant)
                ORDER BY (applicant.status = 'pending') DESC, applicant."createdAt" DESC, applicant.id DESC
            ), '[]'::JSONB)
            FROM (
                SELECT a.id,
                    a.position_id AS "positionId",
                    u.full_name AS "applicantName",
                    u.email AS "applicantEmail",
                    (
                        SELECT COALESCE(jsonb_agg(jsonb_build_object('network', l.network, 'url', l.url) ORDER BY l.id), '[]'::JSONB)
                        FROM public.user_social_links l
                        WHERE l.user_id = u.id
                    ) AS contacts,
                    p.title AS position,
                    a.cover_letter AS "coverLetter",
                    a.status,
                    a.resolution_reason AS "resolutionReason",
                    a.created_at AS "createdAt",
                    w.closed_at IS NULL AND p.is_open AND p.deleted_at IS NULL AS "canAccept",
                    jsonb_build_object('percent', round(skill_match.percent, 2), 'skills', skill_match.skills) AS match
                FROM public.team_positions p
                    JOIN public.applications a ON a.position_id = p.id
                    JOIN public.users u ON u.id = a.applicant_id
                    CROSS JOIN LATERAL public.get_position_match(p.id, a.applicant_id) skill_match
                WHERE p.team_id = requested_team_id
            ) applicant
        ) END AS "incomingApplications"
    FROM project_data w
)
SELECT COALESCE(jsonb_agg(to_jsonb(details)), '[]'::JSONB)
FROM details;
$$;
CREATE OR REPLACE FUNCTION public.search_teams(
    selected_skills INTEGER[],
    before_id INTEGER,
    viewer_id INTEGER,
    result_limit INTEGER,
    match_any_skill BOOLEAN DEFAULT FALSE
) RETURNS TABLE (
    id INTEGER,
    name TEXT,
    description TEXT,
    member_count INTEGER,
    positions TEXT[],
    required_skills TEXT[],
    position_ids INTEGER[],
    is_member BOOLEAN,
    application_positions JSONB,
    has_pending_application BOOLEAN
) LANGUAGE sql STABLE AS $$
WITH open_positions AS (
    SELECT p.id, p.team_id, p.title, p.category_id
    FROM public.team_positions p
    JOIN public.teams t ON t.id = p.team_id
    WHERE p.is_open AND p.deleted_at IS NULL
        AND t.closed_at IS NULL AND t.deleted_at IS NULL
        AND t.id < before_id
), page AS (
    SELECT t.*
    FROM public.teams t
    WHERE t.id < before_id AND t.closed_at IS NULL AND t.deleted_at IS NULL
        AND EXISTS (SELECT 1 FROM open_positions p WHERE p.team_id = t.id)
        AND (
            COALESCE(cardinality(selected_skills), 0) = 0
            OR (
                SELECT count(*)
                FROM unnest(selected_skills) selected(skill_id)
                WHERE EXISTS (
                    SELECT 1
                    FROM open_positions p
                    JOIN public.position_required_skills r ON r.position_id = p.id
                    JOIN public.skills s ON s.id = r.skill_id AND s.is_active
                    JOIN public.skill_categories c ON c.id = s.category_id AND c.is_active
                    WHERE p.team_id = t.id AND r.skill_id = selected.skill_id
                )
            ) >= CASE WHEN match_any_skill THEN 1 ELSE cardinality(selected_skills) END
        )
    ORDER BY t.id DESC
    LIMIT result_limit
), page_positions AS (
    SELECT p.*
    FROM open_positions p
    JOIN page t ON t.id = p.team_id
), position_skills AS (
    SELECT p.id AS position_id, p.team_id, s.name
    FROM page_positions p
    JOIN public.position_required_skills r ON r.position_id = p.id
    JOIN public.skills s ON s.id = r.skill_id
    JOIN public.skill_categories c ON c.id = s.category_id AND c.is_active
)
SELECT t.id, t.name::TEXT, t.description::TEXT,
    (SELECT count(*)::INTEGER FROM public.team_members m WHERE m.team_id = t.id AND m.left_at IS NULL),
    ARRAY(SELECT p.title::TEXT FROM page_positions p WHERE p.team_id = t.id ORDER BY p.id),
    ARRAY(SELECT DISTINCT s.name::TEXT FROM position_skills s WHERE s.team_id = t.id ORDER BY s.name::TEXT),
    ARRAY(SELECT p.id FROM page_positions p WHERE p.team_id = t.id ORDER BY p.id),
    COALESCE(t.captain_id = viewer_id, FALSE) OR EXISTS (
        SELECT 1 FROM public.team_members m
        WHERE m.team_id = t.id AND m.user_id = viewer_id AND m.left_at IS NULL
    ),
    (
        SELECT jsonb_agg(jsonb_build_object(
            'id', p.id, 'title', p.title, 'category', c.name,
            'skills', ARRAY(SELECT s.name FROM position_skills s WHERE s.position_id = p.id ORDER BY s.name),
            'hasPendingApplication', EXISTS (
                SELECT 1 FROM public.applications a
                WHERE a.position_id = p.id AND a.applicant_id = viewer_id AND a.status = 'pending'
            )
        ) ORDER BY p.id)
        FROM page_positions p
        JOIN public.position_categories c ON c.id = p.category_id
        WHERE p.team_id = t.id
    ),
    EXISTS (
        SELECT 1 FROM public.applications a
        JOIN public.team_positions p ON p.id = a.position_id
        WHERE p.team_id = t.id AND a.applicant_id = viewer_id AND a.status = 'pending'
    )
FROM page t
ORDER BY t.id DESC;
$$;
