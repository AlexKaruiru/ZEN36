-- AddBatches (proc). Generated from the EF model on 2026-12-30; reviewed by: Claude (new tables; new columns empty or with a default, no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE proc.goods_receipt_batches (
    id uuid NOT NULL,
    line_id uuid NOT NULL,
    code character varying(50) NOT NULL,
    expiry_date date,
    quantity numeric(19,4) NOT NULL,
    CONSTRAINT pk_goods_receipt_batches PRIMARY KEY (id),
    CONSTRAINT ck_goods_receipt_batches_quantity CHECK (quantity > 0),
    CONSTRAINT fk_goods_receipt_batches_goods_receipt_lines_line_id FOREIGN KEY (line_id) REFERENCES proc.goods_receipt_lines (id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX ix_goods_receipt_batches_line_id_code ON proc.goods_receipt_batches (line_id, code);
