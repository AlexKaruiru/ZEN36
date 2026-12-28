-- Correcting a waiting record (proc). Hand-written; reviewed by: Claude (triggers only, no data change).
-- Until it is decided, whoever may enter a record may also correct it: all but its number, its lines replaced by new ones.
-- From the decision on, everything is fixed as before. The audit log keeps the lines that were replaced.

CREATE OR REPLACE FUNCTION proc.fn_order_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR (OLD.status NOT IN ('Pending', 'Returned') AND (
           NEW.supplier_code <> OLD.supplier_code OR NEW.currency_code <> OLD.currency_code OR NEW.order_date <> OLD.order_date
        OR NEW.warehouse_code IS DISTINCT FROM OLD.warehouse_code OR NEW.net_total <> OLD.net_total)) THEN
        RAISE EXCEPTION 'Purchase order % number cannot change, nor anything else once it is decided', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.state <> 'Open' AND NEW.state <> OLD.state THEN
        RAISE EXCEPTION 'Purchase order % is % and cannot reopen', OLD.number, OLD.state USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE OR REPLACE FUNCTION proc.fn_purchase_order_lines_no_delete() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM proc.purchase_orders WHERE id = OLD.order_id AND status IN ('Pending', 'Returned')) THEN
        RAISE EXCEPTION 'DELETE on proc.purchase_order_lines is not allowed: the order is decided' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END $$;

DROP TRIGGER trg_purchase_order_lines_no_delete ON proc.purchase_order_lines;
CREATE TRIGGER trg_purchase_order_lines_no_delete BEFORE DELETE ON proc.purchase_order_lines FOR EACH ROW EXECUTE FUNCTION proc.fn_purchase_order_lines_no_delete();
