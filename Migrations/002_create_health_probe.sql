CREATE TABLE health_probe (
    id INTEGER PRIMARY KEY,
    nonce TEXT NOT NULL,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT now()
);
