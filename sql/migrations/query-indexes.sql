CREATE INDEX IF NOT EXISTS team_positions_open_team_idx ON public.team_positions (team_id)
WHERE is_open
    AND deleted_at IS NULL;

CREATE INDEX IF NOT EXISTS team_members_current_user_idx ON public.team_members (user_id, team_id)
WHERE left_at IS NULL;

CREATE INDEX IF NOT EXISTS applications_applicant_idx ON public.applications (applicant_id, created_at DESC);

CREATE INDEX IF NOT EXISTS applications_position_idx ON public.applications (position_id);

