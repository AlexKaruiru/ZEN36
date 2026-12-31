-- AddOffers (inv). Generated from the EF model on 2026-12-31; reviewed by: Claude (new tables; item codes were unique already, no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE inv.items ADD CONSTRAINT ak_items_code UNIQUE (code);

CREATE TABLE inv.offers (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(60) NOT NULL,
    kind character varying(20) NOT NULL,
    value numeric(19,4) NOT NULL,
    quantity integer,
    free_quantity integer,
    first_day date NOT NULL,
    last_day date NOT NULL,
    days_mask integer NOT NULL,
    from_time time without time zone,
    to_time time without time zone,
    stopped_at timestamp with time zone,
    stopped_by character varying(100),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    deleted_by character varying(100),
    deleted_at timestamp with time zone,
    status character varying(20) NOT NULL,
    maker character varying(100),
    verified_by character varying(100),
    verified_at timestamp with time zone,
    verifier_remarks character varying(500),
    CONSTRAINT pk_offers PRIMARY KEY (id),
    CONSTRAINT ck_offers_quantities CHECK ((kind = 'BuyGet') = (free_quantity IS NOT NULL) AND (kind IN ('PercentOff', 'AmountOff') OR quantity IS NOT NULL) AND (quantity IS NULL OR quantity > 0) AND (free_quantity IS NULL OR free_quantity > 0)),
    CONSTRAINT ck_offers_stopped CHECK ((stopped_at IS NULL) = (stopped_by IS NULL)),
    CONSTRAINT ck_offers_time CHECK (last_day >= first_day AND days_mask BETWEEN 1 AND 127 AND (from_time IS NULL OR to_time IS NULL OR to_time > from_time)),
    CONSTRAINT ck_offers_value CHECK (value > 0 AND (kind IN ('AmountOff', 'SetPrice') OR value <= 100))
);

CREATE TABLE inv.offer_scopes (
    id uuid NOT NULL,
    offer_id uuid NOT NULL,
    item_code character varying(30),
    group_code character varying(30),
    CONSTRAINT pk_offer_scopes PRIMARY KEY (id),
    CONSTRAINT ck_offer_scopes_one CHECK ((item_code IS NULL) <> (group_code IS NULL)),
    CONSTRAINT fk_offer_scopes_item_groups_group_code FOREIGN KEY (group_code) REFERENCES inv.item_groups (code) ON DELETE RESTRICT,
    CONSTRAINT fk_offer_scopes_items_item_code FOREIGN KEY (item_code) REFERENCES inv.items (code) ON DELETE RESTRICT,
    CONSTRAINT fk_offer_scopes_offers_offer_id FOREIGN KEY (offer_id) REFERENCES inv.offers (id) ON DELETE CASCADE
);

CREATE INDEX ix_offer_scopes_group_code ON inv.offer_scopes (group_code);

CREATE INDEX ix_offer_scopes_item_code ON inv.offer_scopes (item_code);

CREATE UNIQUE INDEX ix_offer_scopes_offer_id_group_code ON inv.offer_scopes (offer_id, group_code) WHERE group_code IS NOT NULL;

CREATE UNIQUE INDEX ix_offer_scopes_offer_id_item_code ON inv.offer_scopes (offer_id, item_code) WHERE item_code IS NOT NULL;

CREATE UNIQUE INDEX ix_offers_code ON inv.offers (code);

CREATE INDEX ix_offers_last_day ON inv.offers (last_day);
