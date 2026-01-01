CREATE TABLE bookings (
    id BIGSERIAL PRIMARY KEY,
    guest_name TEXT NOT NULL,
    room TEXT NOT NULL,
    check_in DATE NOT NULL,
    check_out DATE NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    CHECK (check_out > check_in)
);
