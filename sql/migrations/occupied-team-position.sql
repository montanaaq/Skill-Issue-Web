CREATE UNIQUE INDEX IF NOT EXISTS team_member_positions_occupied_unique
    ON public.team_member_positions (position_id)
    WHERE ended_at IS NULL;
