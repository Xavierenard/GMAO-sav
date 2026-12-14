SET search_path TO gmao;
\set ON_ERROR_STOP 0
UPDATE facture SET total_ht = 1;
DELETE FROM facture;
UPDATE journal_audit SET table_cible='x';
DELETE FROM journal_audit;
UPDATE facture SET statut='PAYEE';
SELECT statut FROM facture;
