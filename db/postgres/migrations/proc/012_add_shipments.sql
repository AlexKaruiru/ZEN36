-- AddShipments (proc). Generated from the EF model on 2026-12-31; reviewed by: Claude (new tables and empty columns only)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE proc.goods_receipts ADD shipment_id uuid;

ALTER TABLE proc.goods_receipts ADD shipment_number character varying(20);

CREATE TABLE proc.shipments (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    mode character varying(20) NOT NULL,
    carrier character varying(100),
    transport_number character varying(50),
    containers character varying(200),
    port character varying(100),
    agent character varying(100),
    declaration_number character varying(50),
    entry_number character varying(50),
    notes character varying(500),
    departed_on date,
    expected_on date,
    arrived_on date,
    free_until date,
    cleared_on date,
    closed_at timestamp with time zone,
    closed_by character varying(100),
    revision integer NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_shipments PRIMARY KEY (id)
);

CREATE TABLE proc.shipment_costs (
    id uuid NOT NULL,
    shipment_id uuid NOT NULL,
    line_no integer NOT NULL,
    description character varying(200) NOT NULL,
    amount numeric(19,4) NOT NULL,
    basis character varying(20) NOT NULL,
    CONSTRAINT pk_shipment_costs PRIMARY KEY (id),
    CONSTRAINT ck_shipment_costs_amount CHECK (amount > 0),
    CONSTRAINT fk_shipment_costs_shipments_shipment_id FOREIGN KEY (shipment_id) REFERENCES proc.shipments (id) ON DELETE CASCADE
);

CREATE TABLE proc.shipment_orders (
    id uuid NOT NULL,
    shipment_id uuid NOT NULL,
    order_id uuid NOT NULL,
    order_number character varying(20) NOT NULL,
    supplier_name character varying(200) NOT NULL,
    CONSTRAINT pk_shipment_orders PRIMARY KEY (id),
    CONSTRAINT fk_shipment_orders_purchase_orders_order_id FOREIGN KEY (order_id) REFERENCES proc.purchase_orders (id) ON DELETE RESTRICT,
    CONSTRAINT fk_shipment_orders_shipments_shipment_id FOREIGN KEY (shipment_id) REFERENCES proc.shipments (id) ON DELETE CASCADE
);

CREATE TABLE proc.shipment_papers (
    id uuid NOT NULL,
    shipment_id uuid NOT NULL,
    line_no integer NOT NULL,
    kind character varying(100) NOT NULL,
    number character varying(50),
    received_on date,
    CONSTRAINT pk_shipment_papers PRIMARY KEY (id),
    CONSTRAINT fk_shipment_papers_shipments_shipment_id FOREIGN KEY (shipment_id) REFERENCES proc.shipments (id) ON DELETE CASCADE
);

CREATE INDEX ix_goods_receipts_shipment_id ON proc.goods_receipts (shipment_id);

CREATE UNIQUE INDEX ix_shipment_costs_shipment_id_line_no ON proc.shipment_costs (shipment_id, line_no);

CREATE INDEX ix_shipment_orders_order_id ON proc.shipment_orders (order_id);

CREATE UNIQUE INDEX ix_shipment_orders_shipment_id_order_id ON proc.shipment_orders (shipment_id, order_id);

CREATE UNIQUE INDEX ix_shipment_papers_shipment_id_line_no ON proc.shipment_papers (shipment_id, line_no);

CREATE UNIQUE INDEX ix_shipments_number ON proc.shipments (number);

ALTER TABLE proc.goods_receipts ADD CONSTRAINT fk_goods_receipts_shipments_shipment_id FOREIGN KEY (shipment_id) REFERENCES proc.shipments (id) ON DELETE RESTRICT;
