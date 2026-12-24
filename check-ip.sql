SELECT
    ip."IpAddress",
    ip."Role",
    ip."Device",
    c."FullName",
    ip."ExpiresAt"
FROM "IpAccesses" AS ip
LEFT JOIN "Clients" AS c ON c."Id" = ip."ClientId"
ORDER BY ip."Id";
