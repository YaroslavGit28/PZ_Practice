INSERT INTO "IpAccesses"
    ("IpAddress", "Role", "Device", "Comment", "TtlHours", "ExpiresAt", "CreatedAt", "ClientId")
VALUES
    ('192.168.1.24', 'Клиент', 'Телефон Wi-Fi', 'Тестовое подключение FitnessClub', 24, NOW() + INTERVAL '24 hours', NOW(), 1)
ON CONFLICT ("IpAddress")
DO UPDATE SET
    "Role" = 'Клиент',
    "Device" = 'Телефон Wi-Fi',
    "Comment" = 'Тестовое подключение FitnessClub',
    "TtlHours" = 24,
    "ExpiresAt" = NOW() + INTERVAL '24 hours',
    "ClientId" = 1;
