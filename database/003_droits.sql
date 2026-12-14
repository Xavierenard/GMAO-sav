-- Droits du compte applicatif (principe du moindre privilège).
-- À exécuter par un administrateur de la base APRÈS 001_schema.sql, en remplaçant le mot de passe
-- (jamais dans un fichier versionné : le fournir par Azure Key Vault ou à la main).
-- CREATE ROLE gmao_app LOGIN PASSWORD '[MOT DE PASSE]';

GRANT USAGE ON SCHEMA gmao TO gmao_app;
GRANT SELECT, INSERT, UPDATE ON ALL TABLES IN SCHEMA gmao TO gmao_app;
GRANT DELETE ON gmao.ligne_devis, gmao.debourse, gmao.intervention_technicien TO gmao_app;  -- remplacement des lignes d'un brouillon
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA gmao TO gmao_app;
GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA gmao TO gmao_app;

-- Journal d'audit : ajout seulement, ni modification ni suppression par l'application
REVOKE UPDATE, DELETE ON gmao.journal_audit FROM gmao_app;
