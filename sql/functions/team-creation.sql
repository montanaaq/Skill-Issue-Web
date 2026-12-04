CREATE OR REPLACE FUNCTION public.create_team(
        captain INTEGER,
        team_name TEXT,
        team_description TEXT,
        positions JSONB
    ) RETURNS INTEGER LANGUAGE plpgsql AS $$
DECLARE new_team_id INTEGER;
new_position_id INTEGER;
membership INTEGER;
position RECORD;
slot INTEGER;
BEGIN IF jsonb_typeof(positions) IS DISTINCT
FROM 'array' THEN RETURN NULL;
END IF;
IF jsonb_array_length(positions) NOT BETWEEN 1 AND 20 THEN RETURN NULL;
END IF;
IF EXISTS (
    SELECT 1
    FROM jsonb_to_recordset(positions) AS p(
            title TEXT,
            "categoryId" INTEGER,
            count INTEGER,
            "includeCaptain" BOOLEAN,
            skills JSONB
        )
    WHERE p.title IS NULL
        OR length(trim(p.title)) NOT BETWEEN 1 AND 120
        OR p.count IS NULL
        OR p.count NOT BETWEEN 1 AND 20
        OR p."includeCaptain" IS NULL
        OR NOT EXISTS (
            SELECT 1
            FROM public.position_categories c
            WHERE c.id = p."categoryId"
                AND c.is_active
        )
        OR NOT (
            SELECT count(*) BETWEEN 1 AND 20
                AND count(*) = count(DISTINCT s.id) FILTER (
                    WHERE c.id IS NOT NULL
                        AND required."requiredLevel" BETWEEN 1 AND 3
                        AND required.importance BETWEEN 1 AND 3
                )
            FROM jsonb_to_recordset(
                    CASE
                        WHEN jsonb_typeof(p.skills) = 'array' THEN p.skills
                        ELSE '[]'::JSONB
                    END
                ) AS required(
                    "skillId" INTEGER,
                    "requiredLevel" SMALLINT,
                    importance SMALLINT
                )
                LEFT JOIN public.skills s ON s.id = required."skillId"
                AND s.is_active
                LEFT JOIN public.skill_categories c ON c.id = s.category_id
                AND c.is_active
        )
)
OR (
    SELECT sum(p.count) > 20
        OR count(*) FILTER (
            WHERE p."includeCaptain"
        ) > 1
    FROM jsonb_to_recordset(positions) AS p(count INTEGER, "includeCaptain" BOOLEAN)
) THEN RETURN NULL;
END IF;
INSERT INTO public.teams (captain_id, name, description)
VALUES (captain, trim(team_name), trim(team_description))
RETURNING id INTO new_team_id;
INSERT INTO public.team_members (team_id, user_id)
VALUES (new_team_id, captain)
RETURNING id INTO membership;
FOR position IN
SELECT *
FROM jsonb_to_recordset(positions) AS p(
        title TEXT,
        "categoryId" INTEGER,
        count INTEGER,
        "includeCaptain" BOOLEAN,
        skills JSONB
    ) LOOP FOR slot IN 1..position.count LOOP
INSERT INTO public.team_positions (team_id, category_id, title, is_open)
VALUES (
        new_team_id,
        position."categoryId",
        trim(position.title),
        NOT (
            position."includeCaptain"
            AND slot = 1
        )
    )
RETURNING id INTO new_position_id;
INSERT INTO public.position_required_skills (
        position_id,
        skill_id,
        required_level,
        importance
    )
SELECT new_position_id,
    required."skillId",
    required."requiredLevel",
    required.importance
FROM jsonb_to_recordset(position.skills) AS required(
        "skillId" INTEGER,
        "requiredLevel" SMALLINT,
        importance SMALLINT
    );
IF position."includeCaptain"
AND slot = 1 THEN
INSERT INTO public.team_member_positions (
        membership_id,
        position_id,
        position_title_at_assignment
    )
VALUES (
        membership,
        new_position_id,
        trim(position.title)
    );
END IF;
END LOOP;
END LOOP;
INSERT INTO public.team_events (team_id, event_type, actor_user_id)
VALUES (new_team_id, 'team_created', captain);
RETURN new_team_id;
END;
$$;
