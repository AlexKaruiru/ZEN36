-- AddHeldSales (pos). Generated from the EF model on 2026-12-31; reviewed by: Claude (two new tables, no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE pos.held_sales (
    id uuid NOT NULL,
    shift_id uuid NOT NULL,
    till_code character varying(20) NOT NULL,
    warehouse_code character varying(20) NOT NULL,
    client_reference character varying(100) NOT NULL,
    note character varying(100),
    status character varying(20) NOT NULL,
    ended_shift_id uuid,
    ended_at timestamp with time zone,
    ended_by character varying(100),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_held_sales PRIMARY KEY (id),
    CONSTRAINT ck_held_sales_ended CHECK ((status = 'Held') = (ended_shift_id IS NULL) AND (status = 'Held') = (ended_at IS NULL) AND (status = 'Held') = (ended_by IS NULL)),
    CONSTRAINT fk_held_sales_shifts_ended_shift_id FOREIGN KEY (ended_shift_id) REFERENCES pos.shifts (id) ON DELETE RESTRICT,
    CONSTRAINT fk_held_sales_shifts_shift_id FOREIGN KEY (shift_id) REFERENCES pos.shifts (id) ON DELETE RESTRICT
);

CREATE TABLE pos.held_sale_lines (
    id uuid NOT NULL,
    held_sale_id uuid NOT NULL,
    line_no integer NOT NULL,
    item_code character varying(30) NOT NULL,
    pack character varying(20),
    quantity numeric(19,4) NOT NULL,
    unit_price numeric(19,4) NOT NULL,
    tax_code character varying(20),
    price_changed boolean NOT NULL,
    CONSTRAINT pk_held_sale_lines PRIMARY KEY (id),
    CONSTRAINT ck_held_sale_lines_amounts CHECK (quantity > 0 AND unit_price >= 0),
    CONSTRAINT fk_held_sale_lines_held_sales_held_sale_id FOREIGN KEY (held_sale_id) REFERENCES pos.held_sales (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ix_held_sale_lines_held_sale_id_line_no ON pos.held_sale_lines (held_sale_id, line_no);

CREATE UNIQUE INDEX ix_held_sales_client_reference ON pos.held_sales (client_reference);

CREATE INDEX ix_held_sales_ended_shift_id ON pos.held_sales (ended_shift_id);

CREATE INDEX ix_held_sales_shift_id ON pos.held_sales (shift_id);

CREATE INDEX ix_held_sales_warehouse_code_status ON pos.held_sales (warehouse_code, status);
