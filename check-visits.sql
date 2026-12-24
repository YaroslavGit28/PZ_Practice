SELECT
    v."ExternalId",
    c."FullName",
    v."VisitDate",
    v."VisitTime",
    v."Zone",
    v."Status",
    m."RemainingVisits"
FROM "Visits" v
JOIN "Memberships" m ON m."Id" = v."MembershipId"
JOIN "Clients" c ON c."Id" = m."ClientId"
WHERE c."Id" = 1
ORDER BY v."VisitDate" DESC, v."VisitTime" DESC
LIMIT 5;
