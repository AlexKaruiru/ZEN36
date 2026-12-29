-- Sales return guards (sales). Hand-written; reviewed by: Claude (triggers only, no data change).

-- 1) What came back before it was invoiced only grows, like delivered and invoiced.
CREATE OR REPLACE FUNCTION sales.fn_order_line_returned_grows() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.returned < OLD.returned THEN
        RAISE EXCEPTION 'Sales order line %: what was returned cannot be taken back', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_sales_order_lines_returned BEFORE UPDATE ON sales.sales_order_lines FOR EACH ROW EXECUTE FUNCTION sales.fn_order_line_returned_grows();

-- 2) A return is entered once: only its approval and its posting change, and nothing after that. Its lines never change.
CREATE OR REPLACE FUNCTION sales.fn_return_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.posted_at IS NOT NULL THEN
        RAISE EXCEPTION '% is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF NEW.number <> OLD.number OR NEW.order_id <> OLD.order_id OR NEW.delivery_id <> OLD.delivery_id
       OR NEW.invoice_id IS DISTINCT FROM OLD.invoice_id OR NEW.customer_code <> OLD.customer_code OR NEW.date <> OLD.date THEN
        RAISE EXCEPTION 'What % takes back cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_sales_returns_fixed BEFORE UPDATE ON sales.sales_returns FOR EACH ROW EXECUTE FUNCTION sales.fn_return_fixed();
CREATE TRIGGER trg_sales_returns_no_delete BEFORE DELETE ON sales.sales_returns FOR EACH ROW EXECUTE FUNCTION sales.fn_block_change();
CREATE TRIGGER trg_sales_return_lines_frozen BEFORE UPDATE OR DELETE ON sales.sales_return_lines FOR EACH ROW EXECUTE FUNCTION sales.fn_block_change();
