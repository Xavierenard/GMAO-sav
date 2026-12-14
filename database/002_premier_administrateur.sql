-- Premier compte administrateur (les autres personnes sont ajoutées ensuite depuis l'application, §3)
-- entra_oid = "ID d'objet" de la personne dans Microsoft Entra ID (portail Azure > Utilisateurs)
SET search_path = gmao;

INSERT INTO utilisateur (entra_oid, nom, prenom, email, role)
VALUES ('[ID D''OBJET ENTRA]', '[NOM]', '[PRÉNOM]', '[EMAIL]@comete-jparis.fr', 'ADMINISTRATEUR');

-- Types de panne et délais SLA : à compléter par l'administrateur (valeurs « à définir », §30)
-- UPDATE sla_priorite SET delai_prise_en_charge_h = …, delai_resolution_h = … WHERE priorite = 'P1';
