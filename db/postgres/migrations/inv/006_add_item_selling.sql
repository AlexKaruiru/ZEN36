-- AddItemSelling (inv). Generated from the EF model on 2026-12-30; reviewed by: Claude (new columns empty or with a default, no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE inv.items ADD group_code character varying(30);

ALTER TABLE inv.items ADD price numeric(19,4);

ALTER TABLE inv.items ADD tax_code character varying(20);

CREATE TABLE inv.item_barcodes (
    id uuid NOT NULL,
    item_id uuid NOT NULL,
    code character varying(50) NOT NULL,
    pack character varying(20),
    CONSTRAINT pk_item_barcodes PRIMARY KEY (id),
    CONSTRAINT fk_item_barcodes_items_item_id FOREIGN KEY (item_id) REFERENCES inv.items (id) ON DELETE CASCADE
);

CREATE TABLE inv.item_groups (
    id uuid NOT NULL,
    code character varying(30) NOT NULL,
    name character varying(200) NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_item_groups PRIMARY KEY (id),
    CONSTRAINT ak_item_groups_code UNIQUE (code)
);

CREATE TABLE inv.item_packs (
    id uuid NOT NULL,
    item_id uuid NOT NULL,
    name character varying(20) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    price numeric(19,4),
    CONSTRAINT pk_item_packs PRIMARY KEY (id),
    CONSTRAINT ck_item_packs_amounts CHECK (quantity > 0 AND (price IS NULL OR price > 0)),
    CONSTRAINT fk_item_packs_items_item_id FOREIGN KEY (item_id) REFERENCES inv.items (id) ON DELETE CASCADE
);

CREATE INDEX ix_items_group_code ON inv.items (group_code);

ALTER TABLE inv.items ADD CONSTRAINT ck_items_price CHECK (price IS NULL OR price > 0);

CREATE UNIQUE INDEX ix_item_barcodes_code ON inv.item_barcodes (code);

CREATE INDEX ix_item_barcodes_item_id ON inv.item_barcodes (item_id);

CREATE UNIQUE INDEX ix_item_packs_item_id_name ON inv.item_packs (item_id, name);

ALTER TABLE inv.items ADD CONSTRAINT fk_items_item_groups_group_code FOREIGN KEY (group_code) REFERENCES inv.item_groups (code) ON DELETE RESTRICT;
