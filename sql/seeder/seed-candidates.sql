-- Run sql/seeder/seed-skills.sql and install the project routines before this seed.
-- Demo accounts use the password CandidateDemo2026! (PBKDF2-SHA256, 600000 iterations).
-- Captain: captain.candidate-demo@example.com. Existing accounts are not overwritten.
BEGIN;
DO $$
DECLARE
    demo_password_hash CONSTANT TEXT := 'pbkdf2-sha256$600000$ReQyQQFwObxKwBPQomedYA==$s+vpk+vUPQRuywrwRtMcbg+WJcjeuYDUGWUH43szGZU=';
    captain INTEGER;
    demo_team_id INTEGER;
    category INTEGER;
    positions JSONB := '[]'::JSONB;
    required_skills JSONB;
    demo RECORD;
    candidate_id INTEGER;
    target_position_id INTEGER;
    new_application_id INTEGER;
BEGIN
    PERFORM pg_advisory_xact_lock(hashtext('skillissue.seed-candidates'));

    IF EXISTS (
        SELECT 1
        FROM teams t
            JOIN users u ON u.id = t.captain_id
        WHERE lower(u.email) = 'captain.candidate-demo@example.com'
            AND t.name = 'Campus Planner — Candidate Demo'
    ) THEN
        RAISE NOTICE 'The candidate demo already exists. Existing data and decisions were preserved.';
        RETURN;
    END IF;

    INSERT INTO users (email, full_name, password_hash)
    VALUES ('captain.candidate-demo@example.com', 'Demo Captain', demo_password_hash)
    ON CONFLICT (lower(email)) DO NOTHING;

    SELECT id INTO captain
    FROM users
    WHERE lower(email) = 'captain.candidate-demo@example.com';

    FOR demo IN
        SELECT *
        FROM (VALUES
            (
                'Backend Developer', 'Серверная разработка',
                ARRAY['C#', '.NET', 'PostgreSQL', 'Git'],
                ARRAY[2, 2, 2, 1], ARRAY[3, 3, 3, 1]
            ),
            (
                'Frontend Developer', 'Клиентская разработка',
                ARRAY['JavaScript', 'HTML', 'CSS', 'Git'],
                ARRAY[2, 2, 2, 1], ARRAY[3, 2, 2, 1]
            )
        ) AS examples(title, category_name, skills, levels, importance)
    LOOP
        SELECT id INTO category
        FROM position_categories
        WHERE name = demo.category_name AND is_active;

        SELECT jsonb_agg(jsonb_build_object(
            'skillId', s.id,
            'requiredLevel', selected.required_level,
            'importance', selected.importance
        ) ORDER BY selected.ordinality) INTO required_skills
        FROM unnest(demo.skills, demo.levels, demo.importance)
            WITH ORDINALITY AS selected(name, required_level, importance, ordinality)
            JOIN skills s ON s.name = selected.name AND s.is_active
            JOIN skill_categories c ON c.id = s.category_id AND c.is_active;

        IF category IS NULL
            OR jsonb_array_length(required_skills) IS DISTINCT FROM cardinality(demo.skills)
        THEN
            RAISE EXCEPTION 'Run the skill catalog seed and activate the required skills and position categories first.';
        END IF;

        positions := positions || jsonb_build_array(jsonb_build_object(
            'title', demo.title,
            'categoryId', category,
            'count', 1,
            'includeCaptain', FALSE,
            'skills', required_skills
        ));
    END LOOP;

    demo_team_id := public.create_team(
        captain,
        'Campus Planner — Candidate Demo',
        'Build a small campus event planner. The first release needs a C#/.NET HTTP API, '
            'PostgreSQL storage with booking conflict checks, and a responsive interface '
            'in plain JavaScript, HTML and CSS. Prefer candidates who can implement routine '
            'features independently. Git is useful, but the main implementation skills matter more.',
        positions
    );
    IF demo_team_id IS NULL THEN
        RAISE EXCEPTION 'The candidate demo team could not be created.';
    END IF;

    UPDATE team_positions
    SET description = CASE title
        WHEN 'Backend Developer' THEN
            'Implement event and booking endpoints in C#/.NET. Store data in PostgreSQL '
                'and prevent overlapping bookings. Independent routine implementation is enough.'
        WHEN 'Frontend Developer' THEN
            'Build event lists, filters and a booking form using plain JavaScript, HTML and CSS. '
                'Connect the interface to the HTTP API and make it work on mobile screens.'
    END
    WHERE team_id = demo_team_id;

    FOR demo IN
        SELECT *
        FROM (VALUES
            (
                'nora.candidate-demo@example.com', 'Nora Bennett', 'Backend Developer',
                ARRAY['C#', '.NET', 'PostgreSQL', 'Git'], ARRAY[3, 3, 3, 2],
                'I built a small booking API with .NET and PostgreSQL. I can implement endpoints '
                    'and database constraints independently and help review booking conflict handling.'
            ),
            (
                'sam.candidate-demo@example.com', 'Sam Carter', 'Backend Developer',
                ARRAY['C#', '.NET', 'PostgreSQL', 'Git'], ARRAY[2, 2, 2, 2],
                'I have implemented CRUD endpoints and relational schemas in coursework. '
                    'I can take routine backend tasks and would like feedback on more complex queries.'
            ),
            (
                'lina.candidate-demo@example.com', 'Lina Brooks', 'Backend Developer',
                ARRAY['C#', '.NET', 'Git'], ARRAY[3, 3, 2],
                'I am comfortable building .NET APIs. My projects used in-memory storage; '
                    'I have not worked with PostgreSQL yet and would need help with the database part.'
            ),
            (
                'leo.candidate-demo@example.com', 'Leo Morgan', 'Backend Developer',
                ARRAY['C#', '.NET', 'PostgreSQL'], ARRAY[1, 1, 1],
                'I recently finished introductory C# and SQL lessons. I am very enthusiastic '
                    'and consider myself an excellent fit, but I have not shipped a backend project yet.'
            ),
            (
                'maya.candidate-demo@example.com', 'Maya Reed', 'Frontend Developer',
                ARRAY['JavaScript', 'HTML', 'CSS', 'Git'], ARRAY[3, 3, 3, 2],
                'I built responsive interfaces in vanilla JavaScript and connected forms to HTTP APIs. '
                    'I can implement the event list, filters and booking flow independently.'
            ),
            (
                'ethan.candidate-demo@example.com', 'Ethan Hayes', 'Frontend Developer',
                ARRAY['JavaScript', 'HTML', 'Git'], ARRAY[3, 2, 2],
                'I enjoy JavaScript, API calls and form logic. I usually work with ready-made styles '
                    'and need support with responsive CSS layouts.'
            ),
            (
                'quinn.candidate-demo@example.com', 'Quinn Parker', 'Frontend Developer',
                ARRAY['JavaScript', 'HTML', 'CSS'], ARRAY[2, 2, 2],
                'I can build ordinary pages, responsive layouts and simple fetch-based forms. '
                    'I have not listed Git because I am still learning branches and pull requests.'
            ),
            (
                'robin.candidate-demo@example.com', 'Robin Ellis', 'Frontend Developer',
                ARRAY[]::TEXT[], ARRAY[]::INTEGER[], NULL
            )
        ) AS examples(email, full_name, title, skills, levels, cover_letter)
    LOOP
        INSERT INTO users (email, full_name, password_hash)
        VALUES (demo.email, demo.full_name, demo_password_hash)
        ON CONFLICT (lower(email)) DO NOTHING;

        SELECT id INTO candidate_id
        FROM users
        WHERE lower(email) = demo.email;

        INSERT INTO user_skills (user_id, skill_id, skill_level)
        SELECT candidate_id, s.id, selected.skill_level::SMALLINT
        FROM unnest(demo.skills, demo.levels) AS selected(name, skill_level)
            JOIN skills s ON s.name = selected.name
        ON CONFLICT (user_id, skill_id) DO NOTHING;

        SELECT id INTO STRICT target_position_id
        FROM team_positions
        WHERE team_id = demo_team_id AND title = demo.title;

        CALL public.apply_to_team_position(
            demo_team_id, target_position_id, candidate_id, demo.cover_letter, new_application_id
        );
        IF new_application_id IS NULL THEN
            RAISE EXCEPTION 'The demo application for % could not be created.', demo.email;
        END IF;
    END LOOP;

    RAISE NOTICE 'Candidate demo created: /my-projects/%#applications', demo_team_id;
END;
$$;
COMMIT;
