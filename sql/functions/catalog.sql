CREATE OR REPLACE FUNCTION public.get_admin_catalog() RETURNS JSONB LANGUAGE sql STABLE AS $$
SELECT COALESCE(
        jsonb_agg(
            to_jsonb(item)
            ORDER BY item.name,
                item.id
        ),
        '[]'::JSONB
    )
FROM (
        SELECT 'skills' AS kind,
            id,
            name,
            is_active AS "isActive"
        FROM public.skills
        UNION ALL
        SELECT 'position-categories',
            id,
            name,
            is_active
        FROM public.position_categories
    ) AS item;
$$;

CREATE OR REPLACE FUNCTION public.get_team_catalog() RETURNS TABLE (
    kind TEXT,
    id INTEGER,
    name TEXT,
    category_id INTEGER,
    related_skill_ids INTEGER []
) LANGUAGE sql STABLE AS $$ WITH active_skills AS (
    SELECT s.id,
        s.name,
        s.category_id
    FROM public.skills AS s
        JOIN public.skill_categories AS c ON c.id = s.category_id
    WHERE s.is_active
        AND c.is_active
),
relations AS (
    SELECT first_skill_id AS skill_id,
        second_skill_id AS related_id
    FROM public.skill_relations
    UNION ALL
    SELECT second_skill_id,
        first_skill_id
    FROM public.skill_relations
),
related_skills AS (
    SELECT r.skill_id,
        array_agg(
            r.related_id
            ORDER BY r.related_id
        ) AS ids
    FROM relations AS r
        JOIN active_skills AS s ON s.id = r.related_id
    GROUP BY r.skill_id
)
SELECT 'skill',
    s.id,
    s.name::TEXT,
    s.category_id,
    COALESCE(r.ids, ARRAY []::INTEGER [])
FROM active_skills AS s
    LEFT JOIN related_skills AS r ON r.skill_id = s.id
UNION ALL
SELECT 'category',
    c.id,
    c.name::TEXT,
    NULL::INTEGER,
    NULL::INTEGER []
FROM public.position_categories c
WHERE c.is_active
ORDER BY 1,
    3;
$$;
