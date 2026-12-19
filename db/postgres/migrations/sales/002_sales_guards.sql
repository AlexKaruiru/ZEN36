-- Sales guards (sales). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The sales schema has its own copy of the block function: modules never depend on another module's schema.

CREATE OR REPLACE FUNCTION sales.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on sales.% is not allowed: sales records are kept for audit', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) An order's number, customer and currency never change; once approved its lines' terms are fixed and
--    delivered / invoiced quantities only grow.
CREATE OR REPLACE FUNCTION sales.fn_order_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.customer_code <> OLD.customer_code OR NEW.currency_code <> OLD.currency_code THEN
        RAISE EXCEPTION 'Sales order % number, customer and currency cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.state <> 'Open' AND NEW.state <> OLD.state THEN
        RAISE EXCEPTION 'Sales order % is % and cannot reopen', OLD.number, OLD.state USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_sales_orders_fixed BEFORE UPDATE ON sales.sales_orders FOR EACH ROW EXECUTE FUNCTION sales.fn_order_fixed();

CREATE OR REPLACE FUNCTION sales.fn_order_line_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.order_id <> OLD.order_id OR NEW.line_no <> OLD.line_no
       OR NEW.item_code IS DISTINCT FROM OLD.item_code OR NEW.income_account_code <> OLD.income_account_code
       OR NEW.quantity <> OLD.quantity OR NEW.unit_price <> OLD.unit_price OR NEW.tax_code IS DISTINCT FROM OLD.tax_code
       OR NEW.delivered < OLD.delivered OR NEW.invoiced < OLD.invoiced THEN
        RAISE EXCEPTION 'Sales order line % terms cannot change', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_sales_order_lines_fixed BEFORE UPDATE ON sales.sales_order_lines FOR EACH ROW EXECUTE FUNCTION sales.fn_order_line_fixed();

-- 2) Posted deliveries are frozen; delivery lines never change.
CREATE OR REPLACE FUNCTION sales.fn_delivery_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.posted_at IS NOT NULL THEN
        RAISE EXCEPTION '% is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_deliveries_posted_fixed BEFORE UPDATE ON sales.deliveries FOR EACH ROW EXECUTE FUNCTION sales.fn_delivery_posted_fixed();

-- 3) Nothing is deleted; delivery lines, invoices and invoice lines never change.
CREATE TRIGGER trg_sales_orders_no_delete BEFORE DELETE ON sales.sales_orders FOR EACH ROW EXECUTE FUNCTION sales.fn_block_change();
CREATE TRIGGER trg_sales_order_lines_no_delete BEFORE DELETE ON sales.sales_order_lines FOR EACH ROW EXECUTE FUNCTION sales.fn_block_change();
CREATE TRIGGER trg_deliveries_no_delete BEFORE DELETE ON sales.deliveries FOR EACH ROW EXECUTE FUNCTION sales.fn_block_change();
CREATE TRIGGER trg_delivery_lines_frozen BEFORE UPDATE OR DELETE ON sales.delivery_lines FOR EACH ROW EXECUTE FUNCTION sales.fn_block_change();
CREATE TRIGGER trg_sales_invoices_frozen BEFORE UPDATE OR DELETE ON sales.sales_invoices FOR EACH ROW EXECUTE FUNCTION sales.fn_block_change();
CREATE TRIGGER trg_sales_invoice_lines_frozen BEFORE UPDATE OR DELETE ON sales.sales_invoice_lines FOR EACH ROW EXECUTE FUNCTION sales.fn_block_change();
