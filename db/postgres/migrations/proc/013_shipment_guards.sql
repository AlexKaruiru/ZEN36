-- Shipment guards (proc). Hand-written; reviewed by: Claude (triggers only, no data change).
-- A shipment is a working file: its papers and expected costs may be changed and removed until it is closed. Its number stays, and it is never deleted.
CREATE OR REPLACE FUNCTION proc.fn_shipment_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number THEN
        RAISE EXCEPTION 'The number of % cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_shipments_fixed BEFORE UPDATE ON proc.shipments FOR EACH ROW EXECUTE FUNCTION proc.fn_shipment_fixed();
CREATE TRIGGER trg_shipments_no_delete BEFORE DELETE ON proc.shipments FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();

CREATE OR REPLACE FUNCTION proc.fn_shipment_row_open() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    file record;
BEGIN
    SELECT number, closed_at INTO file FROM proc.shipments WHERE id = CASE WHEN TG_OP = 'DELETE' THEN OLD.shipment_id ELSE NEW.shipment_id END;
    IF file.closed_at IS NOT NULL THEN
        RAISE EXCEPTION '% is closed and cannot change', file.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
END $$;

CREATE TRIGGER trg_shipment_orders_open BEFORE INSERT OR UPDATE OR DELETE ON proc.shipment_orders FOR EACH ROW EXECUTE FUNCTION proc.fn_shipment_row_open();
CREATE TRIGGER trg_shipment_papers_open BEFORE INSERT OR UPDATE OR DELETE ON proc.shipment_papers FOR EACH ROW EXECUTE FUNCTION proc.fn_shipment_row_open();
CREATE TRIGGER trg_shipment_costs_open BEFORE INSERT OR UPDATE OR DELETE ON proc.shipment_costs FOR EACH ROW EXECUTE FUNCTION proc.fn_shipment_row_open();
