CREATE OR REPLACE FUNCTION public.get_position_match(
        position_id_to_match INTEGER,
        candidate_id INTEGER
    ) RETURNS TABLE (percent NUMERIC, skills JSONB) LANGUAGE sql STABLE AS $$
SELECT 100 * sum(
        LEAST(COALESCE(us.skill_level, 0), r.required_level)::NUMERIC / r.required_level * r.importance
    ) / sum(r.importance),
    COALESCE(
        jsonb_agg(
            jsonb_build_object(
                'name',
                s.name,
                'requiredLevel',
                r.required_level,
                'importance',
                r.importance,
                'candidateLevel',
                us.skill_level
            )
            ORDER BY r.importance DESC,
                s.name,
                s.id
        ),
        '[]'::JSONB
    )
FROM public.position_required_skills r
    JOIN public.skills s ON s.id = r.skill_id
    AND s.is_active
    JOIN public.skill_categories c ON c.id = s.category_id
    AND c.is_active
    LEFT JOIN public.user_skills us ON us.skill_id = r.skill_id
    AND us.user_id = candidate_id
WHERE r.position_id = position_id_to_match;
$$;
CREATE OR REPLACE FUNCTION public.get_project_recommendations(
        candidate_id INTEGER,
        requested_position_id INTEGER,
        result_limit INTEGER
    ) RETURNS JSONB LANGUAGE sql STABLE AS $$ WITH open_positions AS (
        SELECT p.id,
            p.team_id,
            p.title,
            c.name AS category
        FROM public.team_positions p
            JOIN public.teams t ON t.id = p.team_id
            JOIN public.position_categories c ON c.id = p.category_id
        WHERE (
                requested_position_id IS NULL
                OR p.id = requested_position_id
            )
            AND p.is_open
            AND p.deleted_at IS NULL
            AND t.closed_at IS NULL
            AND t.deleted_at IS NULL
            AND t.captain_id <> candidate_id
            AND NOT EXISTS (
                SELECT 1
                FROM public.team_members m
                WHERE m.team_id = t.id
                    AND m.user_id = candidate_id
                    AND m.left_at IS NULL
            )
            AND NOT EXISTS (
                SELECT 1
                FROM public.applications a
                    JOIN public.team_positions applied ON applied.id = a.position_id
                WHERE applied.team_id = t.id
                    AND a.applicant_id = candidate_id
                    AND a.status = 'pending'
            )
    ),
    best_positions AS (
        SELECT DISTINCT ON (p.team_id) p.*,
            m.percent,
            m.skills
        FROM open_positions p
            CROSS JOIN LATERAL public.get_position_match(p.id, candidate_id) m
        WHERE m.percent > 0
        ORDER BY p.team_id,
            m.percent DESC,
            p.id
    ),
    top_matches AS (
        SELECT id,
            team_id,
            title,
            category,
            percent,
            skills
        FROM best_positions
        ORDER BY percent DESC,
            team_id DESC
        LIMIT result_limit
    )
SELECT COALESCE(
        jsonb_agg(
            jsonb_build_object(
                'teamId',
                t.id,
                'teamName',
                t.name,
                'description',
                t.description,
                'positionId',
                m.id,
                'positionTitle',
                m.title,
                'positionCategory',
                m.category,
                'percent',
                round(m.percent, 2),
                'skills',
                m.skills
            )
            ORDER BY m.percent DESC,
                t.id DESC
        ),
        '[]'::JSONB
    )
FROM top_matches m
    JOIN public.teams t ON t.id = m.team_id;
$$;
