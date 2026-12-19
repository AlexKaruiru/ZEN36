-- EDMS guards (edms). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The edms schema has its own copy of the block function: modules never depend on another module's schema.

CREATE OR REPLACE FUNCTION edms.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on edms.% is not allowed: documents are kept for audit', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) A document keeps its number; retention only grows; an archived document stays archived and unchanged.
CREATE OR REPLACE FUNCTION edms.fn_document_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.current_version < OLD.current_version THEN
        RAISE EXCEPTION 'Document % number and versions cannot go back', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.retain_until IS NOT NULL AND (NEW.retain_until IS NULL OR NEW.retain_until < OLD.retain_until) THEN
        RAISE EXCEPTION 'Document % retention can only be extended', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.archived_at IS NOT NULL THEN
        RAISE EXCEPTION 'Document % is archived and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF NEW.archived_at IS NOT NULL AND (NEW.legal_hold OR NEW.retain_until >= CURRENT_DATE) THEN
        RAISE EXCEPTION 'Document % is under legal hold or retention and cannot be archived', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_documents_rules BEFORE UPDATE ON edms.documents FOR EACH ROW EXECUTE FUNCTION edms.fn_document_rules();

-- 2) Nothing is deleted except record links; versions never change.
CREATE TRIGGER trg_documents_no_delete BEFORE DELETE ON edms.documents FOR EACH ROW EXECUTE FUNCTION edms.fn_block_change();
CREATE TRIGGER trg_folders_no_delete BEFORE DELETE ON edms.folders FOR EACH ROW EXECUTE FUNCTION edms.fn_block_change();
CREATE TRIGGER trg_document_versions_frozen BEFORE UPDATE OR DELETE ON edms.document_versions FOR EACH ROW EXECUTE FUNCTION edms.fn_block_change();
