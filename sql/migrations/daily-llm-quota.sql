ALTER TABLE public.users
    ADD COLUMN IF NOT EXISTS llm_requests_used INTEGER NOT NULL DEFAULT 0 CHECK (llm_requests_used >= 0);
