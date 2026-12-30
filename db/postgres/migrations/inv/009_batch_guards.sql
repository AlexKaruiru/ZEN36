-- Batch guards (inv). Hand-written; reviewed by: Claude (triggers only, no data change).
-- A recall is only as good as its trail: a batch keeps its number and expiry date, and its movements are written once.
CREATE TRIGGER trg_stock_batches_frozen BEFORE UPDATE OR DELETE ON inv.stock_batches FOR EACH ROW EXECUTE FUNCTION inv.fn_block_change();
CREATE TRIGGER trg_batch_moves_frozen BEFORE UPDATE OR DELETE ON inv.batch_moves FOR EACH ROW EXECUTE FUNCTION inv.fn_block_change();
CREATE TRIGGER trg_batch_balances_no_delete BEFORE DELETE ON inv.batch_balances FOR EACH ROW EXECUTE FUNCTION inv.fn_block_change();

CREATE OR REPLACE FUNCTION inv.fn_batch_balance_key_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.batch_id <> OLD.batch_id OR NEW.item_id <> OLD.item_id OR NEW.warehouse_id <> OLD.warehouse_id THEN
        RAISE EXCEPTION 'Batch balance % cannot move to another batch or warehouse', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_batch_balances_key_fixed BEFORE UPDATE ON inv.batch_balances FOR EACH ROW EXECUTE FUNCTION inv.fn_batch_balance_key_fixed();

-- The batches of a line follow the line: replaced while the document waits, fixed once it is decided. A line that is gone already
-- passed its own guard (005).
CREATE OR REPLACE FUNCTION inv.fn_line_batches_no_delete() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT 1 FROM inv.stock_document_lines l JOIN inv.stock_documents d ON d.id = l.document_id
               WHERE l.id = OLD.line_id AND d.status NOT IN ('Pending', 'Returned')) THEN
        RAISE EXCEPTION 'DELETE on inv.stock_document_line_batches is not allowed: the document is decided' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END $$;

CREATE TRIGGER trg_stock_document_line_batches_frozen BEFORE UPDATE ON inv.stock_document_line_batches FOR EACH ROW EXECUTE FUNCTION inv.fn_block_change();
CREATE TRIGGER trg_stock_document_line_batches_no_delete BEFORE DELETE ON inv.stock_document_line_batches FOR EACH ROW EXECUTE FUNCTION inv.fn_line_batches_no_delete();
