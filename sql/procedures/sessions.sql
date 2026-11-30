CREATE OR REPLACE PROCEDURE public.revoke_session(IN session_token_hash BYTEA)
LANGUAGE sql AS $$
UPDATE public.sessions AS s
SET revoked_at = clock_timestamp()
WHERE s.token_hash = session_token_hash
    AND s.revoked_at IS NULL;
$$;

