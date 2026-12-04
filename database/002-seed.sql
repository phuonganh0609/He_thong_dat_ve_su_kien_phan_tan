BEGIN;

INSERT INTO events (id, name, venue, starts_at, total_tickets, remaining_tickets)
VALUES
    ('00000000-0000-0000-0000-000000000001', 'Hội sách cuối tuần', 'Thư viện thành phố', '2027-02-20 09:00:00+07', 120, 120),
    ('00000000-0000-0000-0000-000000000002', 'Đêm nhạc acoustic', 'Nhà văn hóa', '2027-02-21 19:30:00+07', 80, 80),
    ('00000000-0000-0000-0000-000000000003', 'Ngày hội công nghệ', 'Trung tâm hội nghị', '2027-02-27 08:30:00+07', 50, 50)
ON CONFLICT (id) DO NOTHING;

INSERT INTO users (id, name)
VALUES
    ('00000000-0000-0000-0000-000000000101', 'Người dùng mẫu 1'),
    ('00000000-0000-0000-0000-000000000102', 'Người dùng mẫu 2')
ON CONFLICT (id) DO NOTHING;

COMMIT;
