INSERT INTO "IpAccesses"
("IpAddress", "Role", "Device", "Comment", "TtlHours", "ExpiresAt", "CreatedAt", "ClientId")
VALUES
('127.0.0.1', 'Администратор', 'Локальный компьютер', 'Административный доступ', NULL, NULL, NOW(), NULL),
('192.168.4.25', 'Клиент', 'Телефон Wi-Fi', 'Авдеев И. С. (демо)', 24, NOW() + INTERVAL '24 hours', NOW(), 1),
('192.168.4.31', 'Клиент', 'Второй телефон', 'Бирюкова А. Д. (демо)', 24, NOW() + INTERVAL '24 hours', NOW(), 2),
('192.168.4.47', 'Запрещён', 'Чужой ноутбук', 'Доступ запрещён', NULL, NULL, NOW(), NULL)
ON CONFLICT ("IpAddress") DO UPDATE SET
"Role" = EXCLUDED."Role",
"Device" = EXCLUDED."Device",
"Comment" = EXCLUDED."Comment",
"TtlHours" = EXCLUDED."TtlHours",
"ExpiresAt" = EXCLUDED."ExpiresAt",
"ClientId" = EXCLUDED."ClientId";
