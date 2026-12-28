-- Correcting a waiting record (inv). Hand-written; reviewed by: Claude (triggers only, no data change).
-- Until it is decided, whoever may enter a record may also correct it: all but its number and kind, its lines replaced by new ones.
-- From the decision on, everything is fixed as before. The audit log keeps the lines that were replaced.

CREATE OR REPLACE FUNCTION inv.fn_document_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.posted_at IS NOT NULL THEN
        RAISE EXCEPTION '% is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF NEW.number <> OLD.number OR NEW.kind <> OLD.kind OR (OLD.status NOT IN ('Pending', 'Returned') AND (
           NEW.date <> OLD.date OR NEW.warehouse_id <> OLD.warehouse_id OR NEW.to_warehouse_id IS DISTINCT FROM OLD.to_warehouse_id
        OR NEW.contra_account_code IS DISTINCT FROM OLD.contra_account_code)) THEN
        RAISE EXCEPTION '% number and kind cannot change, nor anything else once it is decided', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE OR REPLACE FUNCTION inv.fn_stock_document_lines_no_delete() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM inv.stock_documents WHERE id = OLD.document_id AND status IN ('Pending', 'Returned')) THEN
        RAISE EXCEPTION 'DELETE on inv.stock_document_lines is not allowed: the document is decided' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END $$;

DROP TRIGGER trg_stock_document_lines_no_delete ON inv.stock_document_lines;
CREATE TRIGGER trg_stock_document_lines_no_delete BEFORE DELETE ON inv.stock_document_lines FOR EACH ROW EXECUTE FUNCTION inv.fn_stock_document_lines_no_delete();
