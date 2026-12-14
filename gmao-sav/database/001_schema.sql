-- =====================================================================
-- GMAO SAV COMETE-J.PARIS - Modèle de données V1.0
-- PostgreSQL 16
-- Montants en euros HT (numeric 12,2), quantités numeric 12,3.
-- Toutes les tables métier portent created_at / created_by / updated_at /
-- updated_by : chaque action est rattachée à l'utilisateur qui l'a faite.
-- =====================================================================

CREATE SCHEMA IF NOT EXISTS gmao;
SET search_path TO gmao;

-- ---------------------------------------------------------------------
-- Types énumérés
-- ---------------------------------------------------------------------
CREATE TYPE role_utilisateur   AS ENUM ('ADMINISTRATEUR','RESPONSABLE_SAV','ASSISTANTE_SAV','TECHNICIEN','DIRECTION');
CREATE TYPE priorite_ticket    AS ENUM ('P1','P2','P3','P4');
CREATE TYPE statut_ticket      AS ENUM ('NOUVEAU','QUALIFIE','ATTENTE_DEVIS','ATTENTE_VALIDATION','PLANIFIE','EN_COURS','TERMINE','FACTURE','CLOTURE','CLOTURE_SANS_INTERVENTION');
CREATE TYPE couverture         AS ENUM ('SOUS_GARANTIE','SOUS_CONTRAT','HORS_GARANTIE');
CREATE TYPE type_devis         AS ENUM ('INTERVENTION','PIECES');
CREATE TYPE statut_devis       AS ENUM ('BROUILLON','ENVOYE','ACCEPTE','REFUSE','FACTURE');
CREATE TYPE nature_ligne       AS ENUM ('MAIN_OEUVRE','DEPLACEMENT','SOUS_TRAITANCE','FOURNITURE','PIECE','KIT','ACCESSOIRE','FORFAIT_CONTRAT');
CREATE TYPE statut_intervention AS ENUM ('PLANIFIEE','EN_COURS','TERMINEE','ANNULEE');
CREATE TYPE type_debourse      AS ENUM ('PREVISIONNEL','REEL');
CREATE TYPE type_mouvement     AS ENUM ('ENTREE','SORTIE','INVENTAIRE','RETOUR');
CREATE TYPE type_facture       AS ENUM ('FACTURE','AVOIR');
CREATE TYPE statut_facture     AS ENUM ('BROUILLON','EMISE','DEPOSEE_PA','REJETEE','PAYEE_PARTIEL','PAYEE');
CREATE TYPE mode_deplacement   AS ENUM ('KM','FORFAIT_ZONE','TEMPS_TRAJET');
CREATE TYPE canal_notif        AS ENUM ('MAIL','TEAMS');
CREATE TYPE action_audit       AS ENUM ('CREATION','MODIFICATION','SUPPRESSION','VALIDATION','ANONYMISATION');

-- =====================================================================
-- 1. RÉFÉRENTIEL ET PARAMÈTRES
-- =====================================================================

-- Utilisateurs (synchronisés avec Microsoft Entra ID)
CREATE TABLE utilisateur (
    id              bigserial PRIMARY KEY,
    entra_oid       uuid UNIQUE,                      -- identifiant Entra ID
    nom             text NOT NULL,
    prenom          text NOT NULL,
    email           text NOT NULL UNIQUE,
    role            role_utilisateur NOT NULL,
    qualification   text,                             -- pour le coût horaire par qualification
    actif           boolean NOT NULL DEFAULT true,
    date_sortie     date,
    created_at      timestamptz NOT NULL DEFAULT now(),
    created_by      bigint REFERENCES utilisateur(id),
    updated_at      timestamptz,
    updated_by      bigint REFERENCES utilisateur(id)
);

-- Types d'équipement et garantie par défaut (§6)
CREATE TABLE type_equipement (
    id                      bigserial PRIMARY KEY,
    libelle                 text NOT NULL UNIQUE,
    duree_garantie_mois     integer CHECK (duree_garantie_mois >= 0),  -- à définir
    actif                   boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES utilisateur(id),
    updated_at timestamptz, updated_by bigint REFERENCES utilisateur(id)
);

-- Types de panne (§9)
CREATE TABLE type_panne (
    id      bigserial PRIMARY KEY,
    libelle text NOT NULL UNIQUE,
    actif   boolean NOT NULL DEFAULT true
);

-- SLA standards par priorité (§8), historisés
CREATE TABLE sla_priorite (
    id                      bigserial PRIMARY KEY,
    priorite                priorite_ticket NOT NULL,
    delai_prise_en_charge_h numeric(8,2),             -- à définir
    delai_resolution_h      numeric(8,2),             -- à définir
    heures_ouvrees          boolean NOT NULL DEFAULT true,
    seuil_alerte_pct        integer NOT NULL DEFAULT 80,
    valide_du               date NOT NULL,
    valide_au               date,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES utilisateur(id),
    CHECK (valide_au IS NULL OR valide_au >= valide_du)
);

-- Paramètres de valorisation (§11.3), historisés : clé + valeur datée
-- ex. MODE_DEPLACEMENT, BAREME_KM, FORFAIT_ZONE_1, MAJORATION_NUIT_PCT, METHODE_VALO_PIECES
CREATE TABLE parametre_valorisation (
    id          bigserial PRIMARY KEY,
    cle         text NOT NULL,
    valeur_num  numeric(12,4),
    valeur_txt  text,
    valide_du   date NOT NULL,
    valide_au   date,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES utilisateur(id),
    CHECK (valide_au IS NULL OR valide_au >= valide_du)
);
CREATE INDEX ix_param_cle ON parametre_valorisation (cle, valide_du);

-- Coût horaire chargé par technicien (ou par qualification si utilisateur_id null), historisé
CREATE TABLE cout_horaire (
    id              bigserial PRIMARY KEY,
    utilisateur_id  bigint REFERENCES utilisateur(id),
    qualification   text,
    cout_horaire    numeric(10,2) NOT NULL,
    valide_du       date NOT NULL,
    valide_au       date,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES utilisateur(id),
    CHECK (utilisateur_id IS NOT NULL OR qualification IS NOT NULL),
    CHECK (valide_au IS NULL OR valide_au >= valide_du)
);

-- =====================================================================
-- 2. CLIENTS, SITES, PARC, CONTRATS
-- =====================================================================

CREATE TABLE client (
    id              bigserial PRIMARY KEY,
    code            text NOT NULL UNIQUE,
    raison_sociale  text NOT NULL,
    siret           char(14),
    siren           char(9) GENERATED ALWAYS AS (left(siret, 9)) STORED,  -- facture électronique
    tva_intra       text,
    adresse         text,
    code_postal     text,
    ville           text,
    telephone       text,
    email           text,
    compte_comptable text,
    actif           boolean NOT NULL DEFAULT true,
    anonymise_le    timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES utilisateur(id),
    updated_at timestamptz, updated_by bigint REFERENCES utilisateur(id)
);

CREATE TABLE site (
    id              bigserial PRIMARY KEY,
    client_id       bigint NOT NULL REFERENCES client(id),
    nom             text NOT NULL,
    adresse         text,
    code_postal     text,
    ville           text,
    zone_deplacement text,                            -- pour le forfait par zone
    distance_km     numeric(8,1),                     -- depuis l'agence d'Anthon
    responsable_contact_id bigint,                    -- FK ajoutée après contact
    actif           boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES utilisateur(id),
    updated_at timestamptz, updated_by bigint REFERENCES utilisateur(id)
);
CREATE INDEX ix_site_client ON site (client_id);

CREATE TABLE contact (
    id              bigserial PRIMARY KEY,
    client_id       bigint NOT NULL REFERENCES client(id),
    site_id         bigint REFERENCES site(id),
    nom             text NOT NULL,
    prenom          text,
    fonction        text,
    telephone       text,
    email           text,
    destinataire_factures boolean NOT NULL DEFAULT false,
    fin_relation    date,                             -- départ RGPD : + 3 ans puis anonymisation
    anonymise_le    timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES utilisateur(id),
    updated_at timestamptz, updated_by bigint REFERENCES utilisateur(id)
);
ALTER TABLE site ADD CONSTRAINT fk_site_responsable FOREIGN KEY (responsable_contact_id) REFERENCES contact(id);

CREATE TABLE equipement (
    id                  bigserial PRIMARY KEY,
    site_id             bigint NOT NULL REFERENCES site(id),
    type_equipement_id  bigint NOT NULL REFERENCES type_equipement(id),
    reference           text NOT NULL,
    designation         text NOT NULL,
    numero_serie        text,
    date_installation   date,
    duree_garantie_mois integer CHECK (duree_garantie_mois >= 0),  -- pré-rempli depuis le type
    date_fin_garantie   date GENERATED ALWAYS AS
                        ((date_installation + make_interval(months => duree_garantie_mois))::date) STORED,
    qr_code             uuid NOT NULL UNIQUE DEFAULT gen_random_uuid(),
    actif               boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES utilisateur(id),
    updated_at timestamptz, updated_by bigint REFERENCES utilisateur(id),
    UNIQUE (reference, numero_serie)
);
CREATE INDEX ix_equipement_site ON equipement (site_id);

CREATE TABLE contrat_maintenance (
    id                  bigserial PRIMARY KEY,
    numero              text NOT NULL UNIQUE,
    client_id           bigint NOT NULL REFERENCES client(id),
    date_debut          date NOT NULL,
    date_fin            date NOT NULL,
    inclut_main_oeuvre  boolean NOT NULL DEFAULT true,
    inclut_deplacement  boolean NOT NULL DEFAULT true,
    inclut_pieces       boolean NOT NULL DEFAULT false,
    nb_visites_preventives integer NOT NULL DEFAULT 0,
    sla_prise_en_charge_h numeric(8,2),               -- prime sur le SLA standard si renseigné
    sla_resolution_h    numeric(8,2),
    montant_ht          numeric(12,2),
    periodicite_mois    integer,                      -- 1, 3, 6, 12
    alerte_echeance_jours integer NOT NULL DEFAULT 60,
    actif               boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES utilisateur(id),
    updated_at timestamptz, updated_by bigint REFERENCES utilisateur(id),
    CHECK (date_fin >= date_debut)
);

-- Équipements couverts par un contrat
CREATE TABLE contrat_equipement (
    contrat_id      bigint NOT NULL REFERENCES contrat_maintenance(id) ON DELETE CASCADE,
    equipement_id   bigint NOT NULL REFERENCES equipement(id),
    PRIMARY KEY (contrat_id, equipement_id)
);

-- =====================================================================
-- 3. SAV : TICKETS, DEVIS, INTERVENTIONS, DÉBOURSÉS
-- =====================================================================

CREATE TABLE ticket (
    id                  bigserial PRIMARY KEY,
    numero              text NOT NULL UNIQUE,         -- ex. SAV-2027-00042
    client_id           bigint NOT NULL REFERENCES client(id),
    site_id             bigint NOT NULL REFERENCES site(id),
    equipement_id       bigint REFERENCES equipement(id),
    contact_id          bigint REFERENCES contact(id),
    description         text NOT NULL,
    priorite            priorite_ticket NOT NULL,
    statut              statut_ticket NOT NULL DEFAULT 'NOUVEAU',
    -- qualification (§9)
    type_panne_id       bigint REFERENCES type_panne(id),
    symptomes           text,
    diagnostic_presume  text,
    cause_probable      text,
    pieces_probables    text,
    -- couverture figée au contrôle (§6)
    couverture          couverture,
    contrat_id          bigint REFERENCES contrat_maintenance(id),
    -- SLA (§8)
    echeance_prise_en_charge timestamptz,
    echeance_resolution timestamptz,
    pris_en_charge_le   timestamptz,
    resolu_le           timestamptz,
    suspension_sla_min  integer NOT NULL DEFAULT 0,   -- temps en attente de validation devis
    responsable_id      bigint REFERENCES utilisateur(id),
    cloture_le          timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint NOT NULL REFERENCES utilisateur(id),
    updated_at timestamptz, updated_by bigint REFERENCES utilisateur(id)
);
CREATE INDEX ix_ticket_statut ON ticket (statut, priorite);
CREATE INDEX ix_ticket_equipement ON ticket (equipement_id);
CREATE INDEX ix_ticket_client ON ticket (client_id, created_at);

CREATE TABLE devis (
    id              bigserial PRIMARY KEY,
    numero          text NOT NULL UNIQUE,             -- ex. DEV-2027-00015
    type            type_devis NOT NULL,
    client_id       bigint NOT NULL REFERENCES client(id),
    site_id         bigint REFERENCES site(id),
    ticket_id       bigint REFERENCES ticket(id),     -- null pour une vente de pièces seule
    statut          statut_devis NOT NULL DEFAULT 'BROUILLON',
    date_devis      date NOT NULL DEFAULT current_date,
    validite_jours  integer NOT NULL DEFAULT 30,
    envoye_le       timestamptz,
    decision_le     timestamptz,
    motif_refus     text,
    total_ht        numeric(12,2) NOT NULL DEFAULT 0,
    total_tva       numeric(12,2) NOT NULL DEFAULT 0,
    total_ttc       numeric(12,2) NOT NULL DEFAULT 0,
    conditions      text,
    pdf_document_id bigint,                           -- FK ajoutée après document
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint NOT NULL REFERENCES utilisateur(id),
    updated_at timestamptz, updated_by bigint REFERENCES utilisateur(id)
);
CREATE INDEX ix_devis_ticket ON devis (ticket_id);

CREATE TABLE ligne_devis (
    id              bigserial PRIMARY KEY,
    devis_id        bigint NOT NULL REFERENCES devis(id) ON DELETE CASCADE,
    ordre           integer NOT NULL,
    nature          nature_ligne NOT NULL,
    article_id      bigint,                           -- FK ajoutée après article
    designation     text NOT NULL,
    quantite        numeric(12,3) NOT NULL CHECK (quantite > 0),
    unite           text NOT NULL DEFAULT 'U',
    prix_unitaire_ht numeric(12,2) NOT NULL,
    remise_pct      numeric(5,2) NOT NULL DEFAULT 0,
    taux_tva        numeric(5,2) NOT NULL DEFAULT 20,
    montant_ht      numeric(12,2) GENERATED ALWAYS AS
                    (round(quantite * prix_unitaire_ht * (1 - remise_pct / 100), 2)) STORED
);

CREATE TABLE intervention (
    id              bigserial PRIMARY KEY,
    numero          text NOT NULL UNIQUE,
    ticket_id       bigint NOT NULL REFERENCES ticket(id),
    devis_id        bigint REFERENCES devis(id),
    statut          statut_intervention NOT NULL DEFAULT 'PLANIFIEE',
    debut_prevu     timestamptz NOT NULL,
    fin_prevue      timestamptz NOT NULL,
    debut_reel      timestamptz,
    fin_reelle      timestamptz,
    compte_rendu    text,
    signature_nom   text,
    signature_blob  text,                             -- chemin Azure Blob de l'image de signature
    signe_le        timestamptz,
    saisi_hors_ligne boolean NOT NULL DEFAULT false,
    synchronise_le  timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint NOT NULL REFERENCES utilisateur(id),
    updated_at timestamptz, updated_by bigint REFERENCES utilisateur(id),
    CHECK (fin_prevue > debut_prevu)
);
CREATE INDEX ix_intervention_ticket ON intervention (ticket_id);
CREATE INDEX ix_intervention_planning ON intervention (debut_prevu);

-- Techniciens affectés et temps passé (planning + main d'œuvre réelle)
CREATE TABLE intervention_technicien (
    id              bigserial PRIMARY KEY,
    intervention_id bigint NOT NULL REFERENCES intervention(id) ON DELETE CASCADE,
    technicien_id   bigint NOT NULL REFERENCES utilisateur(id),
    heures_normales numeric(6,2) NOT NULL DEFAULT 0,
    heures_majorees numeric(6,2) NOT NULL DEFAULT 0,  -- nuit / week-end / supplémentaires
    temps_trajet_h  numeric(6,2) NOT NULL DEFAULT 0,
    km_parcourus    numeric(8,1) NOT NULL DEFAULT 0,
    frais_annexes   numeric(10,2) NOT NULL DEFAULT 0, -- péage, repas, hôtel au réel
    saisi_le        timestamptz,                      -- heure réelle de saisie (hors ligne)
    UNIQUE (intervention_id, technicien_id)
);
CREATE INDEX ix_interv_tech ON intervention_technicien (technicien_id);

-- Déboursés prévisionnels (depuis le devis) et réels (après intervention) (§11)
CREATE TABLE debourse (
    id              bigserial PRIMARY KEY,
    type            type_debourse NOT NULL,
    devis_id        bigint REFERENCES devis(id),
    intervention_id bigint REFERENCES intervention(id),
    poste           nature_ligne NOT NULL,
    libelle         text NOT NULL,
    quantite        numeric(12,3) NOT NULL,
    cout_unitaire   numeric(12,4) NOT NULL,           -- valeur en vigueur à la date de l'intervention
    montant         numeric(12,2) GENERATED ALWAYS AS (round(quantite * cout_unitaire, 2)) STORED,
    fournisseur     text,                             -- sous-traitance
    ref_facture_fournisseur text,
    source_parametre_id bigint REFERENCES parametre_valorisation(id),
    source_cout_horaire_id bigint REFERENCES cout_horaire(id),
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES utilisateur(id),
    CHECK (devis_id IS NOT NULL OR intervention_id IS NOT NULL)
);
CREATE INDEX ix_debourse_devis ON debourse (devis_id);
CREATE INDEX ix_debourse_interv ON debourse (intervention_id);

-- =====================================================================
-- 4. STOCK PIÈCES DÉTACHÉES (§13)
-- =====================================================================

CREATE TABLE article (
    id              bigserial PRIMARY KEY,
    reference       text NOT NULL UNIQUE,
    designation     text NOT NULL,
    nature          nature_ligne NOT NULL DEFAULT 'PIECE' CHECK (nature IN ('PIECE','KIT','ACCESSOIRE','FOURNITURE')),
    unite           text NOT NULL DEFAULT 'U',
    prix_vente_ht   numeric(12,2),
    pmp             numeric(12,4) NOT NULL DEFAULT 0, -- prix moyen pondéré, recalculé à chaque entrée
    stock_physique  numeric(12,3) NOT NULL DEFAULT 0,
    stock_reserve   numeric(12,3) NOT NULL DEFAULT 0,
    seuil_minimum   numeric(12,3) NOT NULL DEFAULT 0,
    emplacement     text,
    actif           boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES utilisateur(id),
    updated_at timestamptz, updated_by bigint REFERENCES utilisateur(id)
);
ALTER TABLE ligne_devis ADD CONSTRAINT fk_ligne_devis_article FOREIGN KEY (article_id) REFERENCES article(id);

-- Composition des kits
CREATE TABLE kit_composant (
    kit_id          bigint NOT NULL REFERENCES article(id),
    composant_id    bigint NOT NULL REFERENCES article(id),
    quantite        numeric(12,3) NOT NULL CHECK (quantite > 0),
    PRIMARY KEY (kit_id, composant_id),
    CHECK (kit_id <> composant_id)
);

CREATE TABLE mouvement_stock (
    id              bigserial PRIMARY KEY,
    article_id      bigint NOT NULL REFERENCES article(id),
    type            type_mouvement NOT NULL,
    quantite        numeric(12,3) NOT NULL,           -- positive ; le sens vient du type
    prix_unitaire   numeric(12,4),                    -- prix d'achat (entrée) ou PMP (sortie)
    intervention_id bigint REFERENCES intervention(id), -- pièce consommée sur intervention
    devis_id        bigint REFERENCES devis(id),      -- vente de pièces
    commentaire     text,
    mouvement_le    timestamptz NOT NULL DEFAULT now(),
    created_by      bigint NOT NULL REFERENCES utilisateur(id)
);
CREATE INDEX ix_mvt_article ON mouvement_stock (article_id, mouvement_le);

CREATE TABLE reservation_stock (
    id              bigserial PRIMARY KEY,
    article_id      bigint NOT NULL REFERENCES article(id),
    intervention_id bigint NOT NULL REFERENCES intervention(id) ON DELETE CASCADE,
    quantite        numeric(12,3) NOT NULL CHECK (quantite > 0),
    soldee          boolean NOT NULL DEFAULT false,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES utilisateur(id)
);

-- =====================================================================
-- 5. FACTURATION (§17)
-- =====================================================================

-- Compteur de numérotation continue, sans trou (une ligne par type et par année)
CREATE TABLE compteur_numero (
    prefixe     text NOT NULL,                        -- FAC, AV, SAV, DEV, INT
    annee       integer NOT NULL,
    dernier     integer NOT NULL DEFAULT 0,
    PRIMARY KEY (prefixe, annee)
);

CREATE TABLE facture (
    id              bigserial PRIMARY KEY,
    numero          text UNIQUE,                      -- attribué à l'émission uniquement
    type            type_facture NOT NULL DEFAULT 'FACTURE',
    facture_origine_id bigint REFERENCES facture(id), -- pour un avoir
    client_id       bigint NOT NULL REFERENCES client(id),
    site_livraison_id bigint REFERENCES site(id),     -- adresse de livraison (mention obligatoire)
    devis_id        bigint REFERENCES devis(id),
    intervention_id bigint REFERENCES intervention(id),
    contrat_id      bigint REFERENCES contrat_maintenance(id),
    nature_operation text NOT NULL DEFAULT 'SERVICES' CHECK (nature_operation IN ('BIENS','SERVICES','MIXTE')),
    statut          statut_facture NOT NULL DEFAULT 'BROUILLON',
    date_facture    date,
    date_echeance   date,
    total_ht        numeric(12,2) NOT NULL DEFAULT 0,
    total_tva       numeric(12,2) NOT NULL DEFAULT 0,
    total_ttc       numeric(12,2) NOT NULL DEFAULT 0,
    format_electronique text CHECK (format_electronique IN ('FACTURX','UBL','CII')),
    id_plateforme   text,                             -- identifiant chez la plateforme agréée
    statut_plateforme text,
    exporte_compta_le timestamptz,
    pdf_document_id bigint,
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint NOT NULL REFERENCES utilisateur(id),
    updated_at timestamptz, updated_by bigint REFERENCES utilisateur(id),
    CHECK (type = 'FACTURE' OR facture_origine_id IS NOT NULL),
    CHECK (statut = 'BROUILLON' OR (numero IS NOT NULL AND date_facture IS NOT NULL))
);
CREATE INDEX ix_facture_client ON facture (client_id, date_facture);

CREATE TABLE ligne_facture (
    id              bigserial PRIMARY KEY,
    facture_id      bigint NOT NULL REFERENCES facture(id) ON DELETE CASCADE,
    ordre           integer NOT NULL,
    nature          nature_ligne NOT NULL,
    article_id      bigint REFERENCES article(id),
    designation     text NOT NULL,
    quantite        numeric(12,3) NOT NULL,
    unite           text NOT NULL DEFAULT 'U',
    prix_unitaire_ht numeric(12,2) NOT NULL,
    remise_pct      numeric(5,2) NOT NULL DEFAULT 0,
    taux_tva        numeric(5,2) NOT NULL DEFAULT 20,
    compte_vente    text,
    code_analytique text NOT NULL DEFAULT 'SAV',
    montant_ht      numeric(12,2) GENERATED ALWAYS AS
                    (round(quantite * prix_unitaire_ht * (1 - remise_pct / 100), 2)) STORED
);

CREATE TABLE reglement (
    id              bigserial PRIMARY KEY,
    facture_id      bigint NOT NULL REFERENCES facture(id),
    date_reglement  date NOT NULL,
    montant         numeric(12,2) NOT NULL,
    mode            text,                             -- virement, chèque, LCR…
    reference       text,
    importe         boolean NOT NULL DEFAULT false,   -- importé depuis la compta
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES utilisateur(id)
);

CREATE TABLE relance (
    id              bigserial PRIMARY KEY,
    facture_id      bigint NOT NULL REFERENCES facture(id),
    niveau          integer NOT NULL CHECK (niveau BETWEEN 1 AND 3),
    envoyee_le      timestamptz NOT NULL DEFAULT now(),
    envoyee_par     bigint NOT NULL REFERENCES utilisateur(id),
    commentaire     text
);

-- =====================================================================
-- 6. DOCUMENTS, NOTIFICATIONS, AUDIT
-- =====================================================================

-- Gestion documentaire (§18) : fichiers dans Azure Blob, classement Client > Site > Équipement
CREATE TABLE document (
    id              bigserial PRIMARY KEY,
    categorie       text NOT NULL CHECK (categorie IN ('NOTICE','CERTIFICAT','PHOTO','RAPPORT','DEVIS','FACTURE','AUTRE')),
    nom_fichier     text NOT NULL,
    blob_chemin     text NOT NULL UNIQUE,
    type_mime       text,
    taille_octets   bigint,
    client_id       bigint REFERENCES client(id),
    site_id         bigint REFERENCES site(id),
    equipement_id   bigint REFERENCES equipement(id),
    ticket_id       bigint REFERENCES ticket(id),
    intervention_id bigint REFERENCES intervention(id),
    conserver_jusquau date,                           -- durée de conservation (§25)
    pris_le         timestamptz,                      -- heure réelle de la photo (hors ligne)
    created_at timestamptz NOT NULL DEFAULT now(), created_by bigint NOT NULL REFERENCES utilisateur(id)
);
CREATE INDEX ix_document_equipement ON document (equipement_id);
CREATE INDEX ix_document_intervention ON document (intervention_id);
ALTER TABLE devis   ADD CONSTRAINT fk_devis_pdf   FOREIGN KEY (pdf_document_id) REFERENCES document(id);
ALTER TABLE facture ADD CONSTRAINT fk_facture_pdf FOREIGN KEY (pdf_document_id) REFERENCES document(id);

-- Notifications (§19)
CREATE TABLE notification (
    id              bigserial PRIMARY KEY,
    canal           canal_notif NOT NULL,
    evenement       text NOT NULL,                    -- NOUVEAU_TICKET, TICKET_P1, SLA_80, RUPTURE_STOCK…
    destinataire    text NOT NULL,                    -- email ou canal Teams
    objet_table     text,
    objet_id        bigint,
    envoyee_le      timestamptz,
    erreur          text,
    created_at      timestamptz NOT NULL DEFAULT now()
);

-- Journal d'audit (§24) : écriture seule
CREATE TABLE journal_audit (
    id              bigserial PRIMARY KEY,
    horodatage      timestamptz NOT NULL DEFAULT now(),
    action_le       timestamptz NOT NULL DEFAULT now(), -- heure réelle (saisie hors ligne)
    utilisateur_id  bigint REFERENCES utilisateur(id),
    action          action_audit NOT NULL,
    table_cible     text NOT NULL,
    enregistrement_id bigint NOT NULL,
    ancienne_valeur jsonb,
    nouvelle_valeur jsonb,
    adresse_ip      inet,
    conserver_jusquau date
);
CREATE INDEX ix_audit_cible ON journal_audit (table_cible, enregistrement_id);
CREATE INDEX ix_audit_date ON journal_audit (horodatage);

-- =====================================================================
-- RÈGLES EN BASE
-- =====================================================================

-- Journal d'audit non modifiable : UPDATE interdit, DELETE seulement après échéance de conservation
CREATE FUNCTION audit_protection() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'UPDATE' THEN
        RAISE EXCEPTION 'Le journal d''audit ne peut pas être modifié';
    END IF;
    IF OLD.conserver_jusquau IS NULL OR OLD.conserver_jusquau >= current_date THEN
        RAISE EXCEPTION 'Événement d''audit encore dans sa durée de conservation';
    END IF;
    RETURN OLD;
END $$;
CREATE TRIGGER trg_audit_protection BEFORE UPDATE OR DELETE ON journal_audit
    FOR EACH ROW EXECUTE FUNCTION audit_protection();

-- Facture émise figée : ni suppression, ni changement de numéro, de montant ou de date
CREATE FUNCTION facture_protection() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.statut <> 'BROUILLON' THEN
        IF TG_OP = 'DELETE' THEN
            RAISE EXCEPTION 'Une facture émise ne peut pas être supprimée : émettre un avoir';
        END IF;
        IF NEW.numero IS DISTINCT FROM OLD.numero
           OR NEW.total_ht   IS DISTINCT FROM OLD.total_ht
           OR NEW.total_ttc  IS DISTINCT FROM OLD.total_ttc
           OR NEW.date_facture IS DISTINCT FROM OLD.date_facture
           OR NEW.client_id  IS DISTINCT FROM OLD.client_id THEN
            RAISE EXCEPTION 'Facture % émise : contenu non modifiable', OLD.numero;
        END IF;
    END IF;
    RETURN COALESCE(NEW, OLD);
END $$;
CREATE TRIGGER trg_facture_protection BEFORE UPDATE OR DELETE ON facture
    FOR EACH ROW EXECUTE FUNCTION facture_protection();

-- Numéro suivant, sans trou : à appeler dans la transaction d'émission
CREATE FUNCTION prochain_numero(p_prefixe text, p_annee integer) RETURNS text LANGUAGE plpgsql AS $$
DECLARE n integer;
BEGIN
    INSERT INTO compteur_numero (prefixe, annee, dernier) VALUES (p_prefixe, p_annee, 1)
    ON CONFLICT (prefixe, annee) DO UPDATE SET dernier = compteur_numero.dernier + 1
    RETURNING dernier INTO n;
    RETURN format('%s-%s-%s', p_prefixe, p_annee, lpad(n::text, 5, '0'));
END $$;

-- Couverture d'un équipement à une date (§6)
CREATE FUNCTION couverture_equipement(p_equipement bigint, p_date date,
                                      OUT resultat couverture, OUT contrat bigint)
LANGUAGE sql STABLE AS $$
    SELECT CASE
             WHEN e.date_fin_garantie IS NOT NULL AND p_date <= e.date_fin_garantie THEN 'SOUS_GARANTIE'::couverture
             WHEN c.id IS NOT NULL THEN 'SOUS_CONTRAT'::couverture
             ELSE 'HORS_GARANTIE'::couverture
           END,
           CASE WHEN e.date_fin_garantie IS NOT NULL AND p_date <= e.date_fin_garantie THEN NULL ELSE c.id END
    FROM equipement e
    LEFT JOIN LATERAL (
        SELECT cm.id FROM contrat_equipement ce
        JOIN contrat_maintenance cm ON cm.id = ce.contrat_id
        WHERE ce.equipement_id = e.id AND cm.actif
          AND p_date BETWEEN cm.date_debut AND cm.date_fin
        ORDER BY cm.date_fin DESC LIMIT 1) c ON true
    WHERE e.id = p_equipement;
$$;

-- Mise à jour du stock et du PMP à chaque mouvement
CREATE FUNCTION maj_stock() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE a article%ROWTYPE;
BEGIN
    SELECT * INTO a FROM article WHERE id = NEW.article_id FOR UPDATE;
    IF NEW.type = 'ENTREE' THEN
        UPDATE article SET
            pmp = CASE WHEN a.stock_physique + NEW.quantite > 0
                       THEN (GREATEST(a.stock_physique,0) * a.pmp + NEW.quantite * COALESCE(NEW.prix_unitaire, a.pmp))
                            / (GREATEST(a.stock_physique,0) + NEW.quantite)
                       ELSE a.pmp END,
            stock_physique = a.stock_physique + NEW.quantite
        WHERE id = a.id;
    ELSIF NEW.type IN ('SORTIE') THEN
        NEW.prix_unitaire := COALESCE(NEW.prix_unitaire, a.pmp);   -- valorisation au PMP
        UPDATE article SET stock_physique = a.stock_physique - NEW.quantite WHERE id = a.id;
    ELSIF NEW.type = 'RETOUR' THEN
        UPDATE article SET stock_physique = a.stock_physique + NEW.quantite WHERE id = a.id;
    ELSE -- INVENTAIRE : la quantité est le stock compté
        UPDATE article SET stock_physique = NEW.quantite WHERE id = a.id;
    END IF;
    RETURN NEW;
END $$;
CREATE TRIGGER trg_maj_stock BEFORE INSERT ON mouvement_stock
    FOR EACH ROW EXECUTE FUNCTION maj_stock();

-- =====================================================================
-- VUES DE PILOTAGE (§12, §20)
-- =====================================================================

-- Rentabilité par intervention : CA facturé, déboursés, marge
CREATE VIEW v_rentabilite_intervention AS
SELECT i.id AS intervention_id, i.numero, t.client_id, t.equipement_id,
       COALESCE(ca.ca_ht, 0)                           AS ca_ht,
       COALESCE(dp.montant, 0)                         AS debourse_previsionnel,
       COALESCE(dr.montant, 0)                         AS debourse_reel,
       COALESCE(ca.ca_ht, 0) - COALESCE(dr.montant, 0) AS marge_brute,
       CASE WHEN COALESCE(ca.ca_ht, 0) > 0
            THEN round((COALESCE(ca.ca_ht, 0) - COALESCE(dr.montant, 0)) / ca.ca_ht * 100, 1) END AS taux_marge_pct,
       COALESCE(dr.montant, 0) - COALESCE(dp.montant, 0) AS ecart_debourse
FROM intervention i
JOIN ticket t ON t.id = i.ticket_id
LEFT JOIN LATERAL (SELECT sum(CASE f.type WHEN 'AVOIR' THEN -f.total_ht ELSE f.total_ht END) AS ca_ht
                   FROM facture f WHERE f.intervention_id = i.id AND f.statut <> 'BROUILLON') ca ON true
LEFT JOIN LATERAL (SELECT sum(montant) AS montant FROM debourse d
                   WHERE d.type = 'PREVISIONNEL' AND d.devis_id = i.devis_id) dp ON true
LEFT JOIN LATERAL (SELECT sum(montant) AS montant FROM debourse d
                   WHERE d.type = 'REEL' AND d.intervention_id = i.id) dr ON true;

-- Respect des SLA par ticket
CREATE VIEW v_sla_ticket AS
SELECT t.id AS ticket_id, t.numero, t.priorite, t.statut,
       t.pris_en_charge_le <= t.echeance_prise_en_charge AS prise_en_charge_ok,
       t.resolu_le <= t.echeance_resolution + make_interval(mins => t.suspension_sla_min) AS resolution_ok,
       EXTRACT(epoch FROM (t.resolu_le - t.created_at)) / 3600 AS duree_resolution_h
FROM ticket t;

-- Alertes de réapprovisionnement
CREATE VIEW v_alerte_stock AS
SELECT id, reference, designation, stock_physique, stock_reserve,
       stock_physique - stock_reserve AS disponible, seuil_minimum
FROM article
WHERE actif AND stock_physique - stock_reserve <= seuil_minimum;

-- =====================================================================
-- DONNÉES DE DÉPART
-- =====================================================================
INSERT INTO type_panne (libelle) VALUES
 ('Mécanique'),('Électrique'),('Hydraulique'),('Pneumatique'),('Électronique'),('Logicielle'),('Utilisateur');

INSERT INTO sla_priorite (priorite, valide_du) VALUES
 ('P1', current_date),('P2', current_date),('P3', current_date),('P4', current_date);  -- délais à définir
