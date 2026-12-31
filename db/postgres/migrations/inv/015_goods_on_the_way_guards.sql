-- Goods on the way guards (inv). Hand-written; reviewed by: Claude (triggers only, no data change).
-- What a line says is missing is fixed like its quantity (002). Batch lines cannot be updated at all (009).
CREATE OR REPLACE FUNCTION inv.fn_line_missing_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.missing <> OLD.missing THEN
        RAISE EXCEPTION 'What is missing on stock document line % cannot change', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_stock_document_lines_missing BEFORE UPDATE ON inv.stock_document_lines FOR EACH ROW EXECUTE FUNCTION inv.fn_line_missing_fixed();

-- The warehouse for goods on the way stays that, and no other becomes it.
CREATE OR REPLACE FUNCTION inv.fn_warehouse_transit_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.is_transit <> OLD.is_transit OR (OLD.is_transit AND NOT NEW.is_active) THEN
        RAISE EXCEPTION 'Warehouse % holds goods on the way: that cannot change', OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_warehouses_transit_fixed BEFORE UPDATE ON inv.warehouses FOR EACH ROW EXECUTE FUNCTION inv.fn_warehouse_transit_fixed();

-- Whether a transfer travels is part of what was approved.
CREATE OR REPLACE FUNCTION inv.fn_document_transit_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.transit_warehouse_id IS DISTINCT FROM OLD.transit_warehouse_id AND (OLD.kind = 'Arrival' OR OLD.status NOT IN ('Pending', 'Returned')) THEN
        RAISE EXCEPTION 'Whether % travels cannot change any more', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_stock_documents_transit_fixed BEFORE UPDATE ON inv.stock_documents FOR EACH ROW EXECUTE FUNCTION inv.fn_document_transit_fixed();
