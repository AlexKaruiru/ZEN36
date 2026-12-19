-- Inventory guards (inv). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The inv schema has its own copy of the block function: modules never depend on another module's schema.

CREATE OR REPLACE FUNCTION inv.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on inv.% is not allowed: stock records are kept for audit', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) Item and warehouse codes never change.
CREATE OR REPLACE FUNCTION inv.fn_code_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code THEN
        RAISE EXCEPTION 'Code % cannot change', OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_items_code_fixed BEFORE UPDATE ON inv.items FOR EACH ROW EXECUTE FUNCTION inv.fn_code_fixed();
CREATE TRIGGER trg_warehouses_code_fixed BEFORE UPDATE ON inv.warehouses FOR EACH ROW EXECUTE FUNCTION inv.fn_code_fixed();

-- 2) Posted documents are frozen.
CREATE OR REPLACE FUNCTION inv.fn_document_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.posted_at IS NOT NULL THEN
        RAISE EXCEPTION '% is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_stock_documents_posted_fixed BEFORE UPDATE ON inv.stock_documents FOR EACH ROW EXECUTE FUNCTION inv.fn_document_posted_fixed();

-- 3) A line's item, quantity and cost never change; its value is set once, when the document posts.
CREATE OR REPLACE FUNCTION inv.fn_line_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.document_id <> OLD.document_id OR NEW.item_id <> OLD.item_id OR NEW.quantity <> OLD.quantity
       OR NEW.unit_cost IS DISTINCT FROM OLD.unit_cost OR OLD.value IS NOT NULL THEN
        RAISE EXCEPTION 'Stock document line % cannot change', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_stock_document_lines_fixed BEFORE UPDATE ON inv.stock_document_lines FOR EACH ROW EXECUTE FUNCTION inv.fn_line_fixed();

-- 4) Balances belong to one item in one warehouse.
CREATE OR REPLACE FUNCTION inv.fn_balance_key_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.item_id <> OLD.item_id OR NEW.warehouse_id <> OLD.warehouse_id THEN
        RAISE EXCEPTION 'Stock balance % cannot move to another item or warehouse', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_stock_balances_key_fixed BEFORE UPDATE ON inv.stock_balances FOR EACH ROW EXECUTE FUNCTION inv.fn_balance_key_fixed();

-- 5) Nothing is deleted; the stock card never changes.
CREATE TRIGGER trg_items_no_delete BEFORE DELETE ON inv.items FOR EACH ROW EXECUTE FUNCTION inv.fn_block_change();
CREATE TRIGGER trg_warehouses_no_delete BEFORE DELETE ON inv.warehouses FOR EACH ROW EXECUTE FUNCTION inv.fn_block_change();
CREATE TRIGGER trg_stock_documents_no_delete BEFORE DELETE ON inv.stock_documents FOR EACH ROW EXECUTE FUNCTION inv.fn_block_change();
CREATE TRIGGER trg_stock_document_lines_no_delete BEFORE DELETE ON inv.stock_document_lines FOR EACH ROW EXECUTE FUNCTION inv.fn_block_change();
CREATE TRIGGER trg_stock_balances_no_delete BEFORE DELETE ON inv.stock_balances FOR EACH ROW EXECUTE FUNCTION inv.fn_block_change();
CREATE TRIGGER trg_stock_moves_frozen BEFORE UPDATE OR DELETE ON inv.stock_moves FOR EACH ROW EXECUTE FUNCTION inv.fn_block_change();
