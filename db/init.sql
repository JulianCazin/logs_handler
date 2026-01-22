-- Extension nécessaire pour TimescaleDB (déjà présente dans l'image Docker)
CREATE EXTENSION IF NOT EXISTS timescaledb;

-- Création de la table de migration
CREATE TABLE IF NOT EXISTS migration_logs (
    -- Colonne de temps obligatoire pour TimescaleDB
    migration_start_time    TIMESTAMPTZ NOT NULL,
    
    -- Identifiants
    sub_job_id              VARCHAR(100),
    source_id               VARCHAR(255),
    destination_id          VARCHAR(255),
    
    -- Ton second identifiant (Hash)
    log_hash                CHAR(64) NOT NULL, -- Pour un hash type SHA-256
    
    -- Détails de l'item
    title                   TEXT,
    item_type               VARCHAR(50), -- 'File' ou 'Folder'
    
    -- Chemins et URLs
    source_path             TEXT,
    destination_url         TEXT,
    
    -- Métriques et Status
    item_size               VARCHAR(50), -- Stocké en texte car "1.35 MB" ou "0 Bytes"
    status                  VARCHAR(50), -- 'Successful', 'Failed', etc.
    migration_action        VARCHAR(50), -- 'Add', 'Merge', etc.
    
    -- Compléments
    comment                 TEXT,
    error_code              VARCHAR(100)
);

-- Transformation de la table en Hypertable TimescaleDB
-- On partitionne par tranches de 7 jours (ajustable selon le volume)
SELECT create_hypertable('migration_logs', 'migration_start_time', if_not_exists => TRUE);

-- Indexation du hash pour des recherches rapides (ton second identifiant)
CREATE INDEX IF NOT EXISTS idx_log_hash ON migration_logs (log_hash);