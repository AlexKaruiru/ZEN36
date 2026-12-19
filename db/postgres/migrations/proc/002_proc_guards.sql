-- Procurement guards (proc). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The proc schema has its own copy of the block function: modules never depend on another module's schema.

CREATE OR REPLACE FUNCTION proc.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on proc.% is not allowed: purchasing records are kept for audit', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) An order's number, supplier and currency never change; once approved its lines' terms are fixed and
--    received / invoiced quantities only grow.
CREATE OR REPLACE FUNCTION proc.fn_order_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.supplier_code <> OLD.supplier_code OR NEW.currency_code <> OLD.currency_code THEN
        RAISE EXCEPTION 'Purchase order % number, supplier and currency cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.state <> 'Open' AND NEW.state <> OLD.state THEN
        RAISE EXCEPTION 'Purchase order % is % and cannot reopen', OLD.number, OLD.state USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_purchase_orders_fixed BEFORE UPDATE ON proc.purchase_orders FOR EACH ROW EXECUTE FUNCTION proc.fn_order_fixed();

CREATE OR REPLACE FUNCTION proc.fn_order_line_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.order_id <> OLD.order_id OR NEW.line_no <> OLD.line_no
       OR NEW.item_code IS DISTINCT FROM OLD.item_code OR NEW.expense_account_code IS DISTINCT FROM OLD.expense_account_code
       OR NEW.quantity <> OLD.quantity OR NEW.unit_price <> OLD.unit_price OR NEW.tax_code IS DISTINCT FROM OLD.tax_code
       OR NEW.received < OLD.received OR NEW.invoiced < OLD.invoiced THEN
        RAISE EXCEPTION 'Purchase order line % terms cannot change', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_purchase_order_lines_fixed BEFORE UPDATE ON proc.purchase_order_lines FOR EACH ROW EXECUTE FUNCTION proc.fn_order_line_fixed();

-- 2) Posted receipts are frozen; receipt lines never change.
CREATE OR REPLACE FUNCTION proc.fn_receipt_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.posted_at IS NOT NULL THEN
        RAISE EXCEPTION '% is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_goods_receipts_posted_fixed BEFORE UPDATE ON proc.goods_receipts FOR EACH ROW EXECUTE FUNCTION proc.fn_receipt_posted_fixed();

-- 3) Nothing is deleted; receipt lines, invoices and invoice lines never change.
CREATE TRIGGER trg_purchase_orders_no_delete BEFORE DELETE ON proc.purchase_orders FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();
CREATE TRIGGER trg_purchase_order_lines_no_delete BEFORE DELETE ON proc.purchase_order_lines FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();
CREATE TRIGGER trg_goods_receipts_no_delete BEFORE DELETE ON proc.goods_receipts FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();
CREATE TRIGGER trg_goods_receipt_lines_frozen BEFORE UPDATE OR DELETE ON proc.goods_receipt_lines FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();
CREATE TRIGGER trg_supplier_invoices_frozen BEFORE UPDATE OR DELETE ON proc.supplier_invoices FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();
CREATE TRIGGER trg_supplier_invoice_lines_frozen BEFORE UPDATE OR DELETE ON proc.supplier_invoice_lines FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();
