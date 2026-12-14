-- =====================================================================
-- DONNÉES DE DÉMONSTRATION (fictives) : pour tester l'application de bout en bout.
-- NE JAMAIS EXÉCUTER EN PRODUCTION. Refusé si la base contient déjà des clients.
-- Ordre : 001_schema.sql puis ce fichier. Les comptes de démonstration n'ont pas d'identifiant Microsoft :
-- pour vous connecter, ajoutez votre propre e-mail dans la table utilisateur (voir 002_premier_administrateur.sql).
-- Les délais SLA et coûts ci-dessous sont des valeurs d'exemple, pas les vôtres (§30).
-- =====================================================================
SET search_path = gmao;

DO $$ BEGIN
    IF (SELECT count(*) FROM client) > 0 THEN
        RAISE EXCEPTION 'Base non vide : les données de démonstration ne se chargent que dans une base de test.';
    END IF;
END $$;

-- Utilisateurs fictifs
INSERT INTO utilisateur (nom, prenom, email, role, qualification) VALUES
 ('Démo',  'Admin',       'admin.demo@exemple.test',       'ADMINISTRATEUR', NULL),
 ('Démo',  'Responsable', 'responsable.demo@exemple.test', 'RESPONSABLE_SAV', NULL),
 ('Démo',  'Assistante',  'assistante.demo@exemple.test',  'ASSISTANTE_SAV', NULL),
 ('Alpha', 'Technicien',  'tech.alpha@exemple.test',       'TECHNICIEN', 'Technicien SAV'),
 ('Bravo', 'Technicien',  'tech.bravo@exemple.test',       'TECHNICIEN', 'Technicien SAV'),
 ('Démo',  'Direction',   'direction.demo@exemple.test',   'DIRECTION', NULL);

-- Paramètres d'exemple (à remplacer par vos valeurs)
UPDATE sla_priorite SET delai_prise_en_charge_h = 1,  delai_resolution_h = 8  WHERE priorite = 'P1';
UPDATE sla_priorite SET delai_prise_en_charge_h = 4,  delai_resolution_h = 24 WHERE priorite = 'P2';
UPDATE sla_priorite SET delai_prise_en_charge_h = 8,  delai_resolution_h = 72 WHERE priorite = 'P3';
UPDATE sla_priorite SET delai_prise_en_charge_h = 24, delai_resolution_h = 120 WHERE priorite = 'P4';
INSERT INTO cout_horaire (qualification, cout_horaire, valide_du) VALUES ('Technicien SAV', 45, '2026-01-01');
INSERT INTO parametre_valorisation (cle, valeur_num, valide_du) VALUES ('COUT_KM', 0.60, '2026-01-01');

INSERT INTO type_equipement (libelle, duree_garantie_mois) VALUES ('Variateur', 24), ('Pompe', 12), ('Automate', 36);

INSERT INTO client (code, raison_sociale, ville, email, telephone, created_by) VALUES
 ('DEMO-001', 'Papeteries du Rhône (démo)', 'Vienne',    'contact@papeteries.exemple.test', '0400000001', 1),
 ('DEMO-002', 'Brasserie des Alpes (démo)', 'Grenoble',  'achats@brasserie.exemple.test',   '0400000002', 1),
 ('DEMO-003', 'Logistique Isère (démo)',    'Bourgoin',  'maintenance@logistique.exemple.test', '0400000003', 1);

INSERT INTO site (client_id, nom, ville, distance_km, created_by) VALUES
 ((SELECT id FROM client WHERE code='DEMO-001'), 'Usine principale', 'Vienne', 45, 1),
 ((SELECT id FROM client WHERE code='DEMO-002'), 'Brasserie',        'Grenoble', 95, 1),
 ((SELECT id FROM client WHERE code='DEMO-002'), 'Entrepôt',         'Voreppe', 80, 1),
 ((SELECT id FROM client WHERE code='DEMO-003'), 'Plateforme',       'Bourgoin', 30, 1);

INSERT INTO equipement (site_id, type_equipement_id, reference, designation, numero_serie, date_installation, duree_garantie_mois, created_by)
SELECT v.site_id, v.type_id, v.ref, v.des, v.ns, v.dt, (SELECT duree_garantie_mois FROM type_equipement WHERE id = v.type_id), 1 FROM (VALUES
 ((SELECT id FROM site WHERE nom='Usine principale'), (SELECT id FROM type_equipement WHERE libelle='Variateur'), 'VAR-11', 'Variateur ligne 1',   'D-0001', current_date - 200),
 ((SELECT id FROM site WHERE nom='Usine principale'), (SELECT id FROM type_equipement WHERE libelle='Pompe'),     'POM-20', 'Pompe de circulation', 'D-0002', current_date - 900),
 ((SELECT id FROM site WHERE nom='Brasserie'),        (SELECT id FROM type_equipement WHERE libelle='Automate'),  'AUT-05', 'Automate de brassage', 'D-0003', current_date - 400),
 ((SELECT id FROM site WHERE nom='Brasserie'),        (SELECT id FROM type_equipement WHERE libelle='Pompe'),     'POM-21', 'Pompe de transfert',   'D-0004', current_date - 700),
 ((SELECT id FROM site WHERE nom='Entrepôt'),         (SELECT id FROM type_equipement WHERE libelle='Variateur'), 'VAR-12', 'Variateur convoyeur',  'D-0005', current_date - 1000),
 ((SELECT id FROM site WHERE nom='Plateforme'),       (SELECT id FROM type_equipement WHERE libelle='Automate'),  'AUT-06', 'Automate de quai',     'D-0006', current_date - 60)) AS v(site_id, type_id, ref, des, ns, dt);

-- Tickets à tous les stades (la couverture est calculée par la base, comme dans l'application)
CREATE TEMP TABLE _t (cle text, eq text, prio priorite_ticket, statut statut_ticket, age interval, descr text, pec_h numeric, res_h numeric);
INSERT INTO _t VALUES
 ('nouveau',   'D-0001', 'P3', 'NOUVEAU',            interval '2 hours',  'Alarme intermittente sur le variateur',               8, 72),
 ('qualifie',  'D-0006', 'P2', 'QUALIFIE',           interval '5 hours',   'Automate de quai : écran figé',                       4, 24),
 ('devis',     'D-0002', 'P3', 'ATTENTE_DEVIS',      interval '1 day',    'Fuite sur la pompe, joint à remplacer',               8, 72),
 ('validation','D-0004', 'P3', 'ATTENTE_VALIDATION', interval '2 days',   'Pompe de transfert bruyante, remplacement roulement', 8, 72),
 ('planifie',  'D-0005', 'P2', 'PLANIFIE',           interval '10 hours', 'Variateur convoyeur en défaut',                       4, 24),
 ('encours',   'D-0003', 'P2', 'EN_COURS',           interval '8 hours',  'Automate de brassage : erreur de séquence',           4, 24),
 ('termine',   'D-0001', 'P4', 'TERMINE',            interval '10 days',  'Mise à jour du programme du variateur',               24, 120),
 ('retard',    'D-0003', 'P1', 'NOUVEAU',            interval '3 days',   'Arrêt de la ligne de brassage',                       1, 8);

INSERT INTO ticket (numero, client_id, site_id, equipement_id, description, priorite, statut, couverture,
                    echeance_prise_en_charge, echeance_resolution, pris_en_charge_le, resolu_le, responsable_id, created_at, created_by)
SELECT prochain_numero('SAV', extract(year FROM now())::int), s.client_id, e.site_id, e.id, t.descr, t.prio, t.statut,
       (SELECT resultat FROM couverture_equipement(e.id, current_date)),
       now() - t.age + make_interval(hours => t.pec_h::int), now() - t.age + make_interval(hours => t.res_h::int),
       CASE WHEN t.statut NOT IN ('NOUVEAU') THEN now() - t.age + interval '1 hour' END,
       CASE WHEN t.statut = 'TERMINE' THEN now() - t.age + interval '30 hours' END,
       CASE WHEN t.statut NOT IN ('NOUVEAU') THEN (SELECT id FROM utilisateur WHERE email='responsable.demo@exemple.test') END,
       now() - t.age, (SELECT id FROM utilisateur WHERE email='assistante.demo@exemple.test')
FROM _t t JOIN equipement e ON e.numero_serie = t.eq JOIN site s ON s.id = e.site_id
ORDER BY t.age DESC;

UPDATE ticket SET type_panne_id = (SELECT id FROM type_panne ORDER BY id LIMIT 1)
WHERE statut NOT IN ('NOUVEAU');

-- Devis : brouillon (ticket « devis »), envoyé (ticket « validation »), accepté (ticket « planifie »)
INSERT INTO devis (numero, type, client_id, site_id, ticket_id, statut, envoye_le, decision_le, created_by)
SELECT prochain_numero('DEV', extract(year FROM now())::int), 'INTERVENTION', t.client_id, t.site_id, t.id, d.statut::statut_devis,
       CASE WHEN d.statut <> 'BROUILLON' THEN now() - interval '1 day' END,
       CASE WHEN d.statut = 'ACCEPTE' THEN now() - interval '12 hours' END,
       (SELECT id FROM utilisateur WHERE email='responsable.demo@exemple.test')
FROM (VALUES ('D-0002','BROUILLON'), ('D-0004','ENVOYE'), ('D-0005','ACCEPTE')) AS d(serie, statut)
JOIN equipement e ON e.numero_serie = d.serie
JOIN ticket t ON t.equipement_id = e.id AND t.statut IN ('ATTENTE_DEVIS','ATTENTE_VALIDATION','PLANIFIE');

INSERT INTO ligne_devis (devis_id, ordre, nature, designation, quantite, unite, prix_unitaire_ht)
SELECT d.id, 1, 'MAIN_OEUVRE'::nature_ligne, 'Main-d''œuvre technicien', 3, 'h', 85 FROM devis d
UNION ALL SELECT d.id, 2, 'DEPLACEMENT'::nature_ligne, 'Déplacement', 1, 'forfait', 60 FROM devis d
UNION ALL SELECT d.id, 3, 'PIECE'::nature_ligne, 'Pièce de rechange', 1, 'U', 140 FROM devis d;

UPDATE devis d SET total_ht = s.ht, total_tva = s.tva, total_ttc = s.ht + s.tva
FROM (SELECT devis_id, sum(montant_ht) ht, sum(round(montant_ht * taux_tva / 100, 2)) tva FROM ligne_devis GROUP BY devis_id) s
WHERE s.devis_id = d.id;

INSERT INTO debourse (type, devis_id, poste, libelle, quantite, cout_unitaire, created_by)
SELECT 'PREVISIONNEL'::type_debourse, d.id, 'MAIN_OEUVRE'::nature_ligne, 'Main-d''œuvre', 3, 45, 1 FROM devis d
UNION ALL SELECT 'PREVISIONNEL'::type_debourse, d.id, 'PIECE'::nature_ligne, 'Pièce', 1, 90, 1 FROM devis d;

-- Interventions : une planifiée demain, une en cours, une terminée
INSERT INTO intervention (numero, ticket_id, devis_id, statut, debut_prevu, fin_prevue, debut_reel, fin_reelle, compte_rendu, signature_nom, signe_le, created_by)
SELECT prochain_numero('INT', extract(year FROM now())::int), t.id,
       (SELECT id FROM devis WHERE ticket_id = t.id AND statut = 'ACCEPTE'),
       i.statut::statut_intervention,
       date_trunc('day', now()) + i.debut, date_trunc('day', now()) + i.fin,
       CASE WHEN i.statut IN ('EN_COURS','TERMINEE') THEN date_trunc('day', now()) + i.debut END,
       CASE WHEN i.statut = 'TERMINEE' THEN date_trunc('day', now()) + i.fin END,
       CASE WHEN i.statut = 'TERMINEE' THEN 'Programme mis à jour, essais concluants.' END,
       CASE WHEN i.statut = 'TERMINEE' THEN 'M. Exemple' END,
       CASE WHEN i.statut = 'TERMINEE' THEN date_trunc('day', now()) + i.fin END,
       (SELECT id FROM utilisateur WHERE email='assistante.demo@exemple.test')
FROM (VALUES ('D-0005','PLANIFIEE', interval '1 day 8 hours', interval '1 day 12 hours'),
             ('D-0003','EN_COURS',  interval '0 hours',       interval '4 hours'),
             ('D-0001','TERMINEE',  interval '-9 days 8 hours', interval '-9 days 11 hours')) AS i(serie, statut, debut, fin)
JOIN equipement e ON e.numero_serie = i.serie
JOIN ticket t ON t.equipement_id = e.id AND t.statut::text = CASE i.statut WHEN 'PLANIFIEE' THEN 'PLANIFIE' WHEN 'EN_COURS' THEN 'EN_COURS' ELSE 'TERMINE' END;

INSERT INTO intervention_technicien (intervention_id, technicien_id, heures_normales, temps_trajet_h, km_parcourus)
SELECT i.id, u.id, CASE i.statut WHEN 'TERMINEE' THEN 3 ELSE 0 END, CASE i.statut WHEN 'TERMINEE' THEN 1 ELSE 0 END, CASE i.statut WHEN 'TERMINEE' THEN 40 ELSE 0 END
FROM intervention i JOIN utilisateur u ON u.email = CASE i.statut WHEN 'EN_COURS' THEN 'tech.bravo@exemple.test' ELSE 'tech.alpha@exemple.test' END;

-- Journal d'audit minimal pour les tickets de démonstration
INSERT INTO journal_audit (utilisateur_id, action, table_cible, enregistrement_id, nouvelle_valeur, horodatage, action_le)
SELECT t.created_by, 'CREATION', 'ticket', t.id, jsonb_build_object('numero', t.numero, 'donnees', 'démonstration'), t.created_at, t.created_at FROM ticket t;

DROP TABLE _t;
