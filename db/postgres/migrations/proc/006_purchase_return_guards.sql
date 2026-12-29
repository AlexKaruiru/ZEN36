-- Purchase return guards (proc). Hand-written; reviewed by: Claude (triggers only, no data change).

-- 1) What went back before it was invoiced only grows, like received and invoiced.
CREATE OR REPLACE FUNCTION proc.fn_order_line_returned_grows() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.returned < OLD.returned THEN
        RAISE EXCEPTION 'Purchase order line %: what was returned cannot be taken back', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_purchase_order_lines_returned BEFORE UPDATE ON proc.purchase_order_lines FOR EACH ROW EXECUTE FUNCTION proc.fn_order_line_returned_grows();

-- 2) A return is entered once: only its approval and its posting change, and nothing after that. Its lines never change.
CREATE OR REPLACE FUNCTION proc.fn_return_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.posted_at IS NOT NULL THEN
        RAISE EXCEPTION '% is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF NEW.number <> OLD.number OR NEW.order_id <> OLD.order_id OR NEW.receipt_id <> OLD.receipt_id
       OR NEW.invoice_id IS DISTINCT FROM OLD.invoice_id OR NEW.supplier_code <> OLD.supplier_code OR NEW.date <> OLD.date THEN
        RAISE EXCEPTION 'What % sends back cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_purchase_returns_fixed BEFORE UPDATE ON proc.purchase_returns FOR EACH ROW EXECUTE FUNCTION proc.fn_return_fixed();
CREATE TRIGGER trg_purchase_returns_no_delete BEFORE DELETE ON proc.purchase_returns FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();
CREATE TRIGGER trg_purchase_return_lines_frozen BEFORE UPDATE OR DELETE ON proc.purchase_return_lines FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();
