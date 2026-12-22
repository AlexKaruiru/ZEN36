-- Banking guards (bnk). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The access trail and posted GL batches are audit evidence: kept as they are.

CREATE OR REPLACE FUNCTION bnk.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on bnk.% is not allowed: access and GL records are kept', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) Access requests are never deleted; what was asked and by whom never changes; done or rejected requests never change.
CREATE OR REPLACE FUNCTION bnk.fn_access_request_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.status IN (3, 5) THEN
        RAISE EXCEPTION 'Access request % is closed', OLD.number USING ERRCODE = 'restrict_violation';
    END IF;
    IF (NEW.number, NEW.kind, NEW.reason, NEW.staff_code, NEW.core_branch_code, NEW.roles, NEW.requested_by)
        IS DISTINCT FROM (OLD.number, OLD.kind, OLD.reason, OLD.staff_code, OLD.core_branch_code, OLD.roles, OLD.requested_by) THEN
        RAISE EXCEPTION 'Access request % cannot be rewritten', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_access_requests_rules BEFORE UPDATE ON bnk.access_requests FOR EACH ROW EXECUTE FUNCTION bnk.fn_access_request_rules();
CREATE TRIGGER trg_access_requests_no_delete BEFORE DELETE ON bnk.access_requests FOR EACH ROW EXECUTE FUNCTION bnk.fn_block_change();

-- 2) Core users are never deleted (they are disabled); the staff code never changes.
CREATE OR REPLACE FUNCTION bnk.fn_core_user_keys() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.staff_code <> OLD.staff_code THEN
        RAISE EXCEPTION 'Core user staff code % cannot change', OLD.staff_code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_core_users_keys BEFORE UPDATE ON bnk.core_users FOR EACH ROW EXECUTE FUNCTION bnk.fn_core_user_keys();
CREATE TRIGGER trg_core_users_no_delete BEFORE DELETE ON bnk.core_users FOR EACH ROW EXECUTE FUNCTION bnk.fn_block_change();

-- 3) GL batches are never deleted, a posted batch never changes, and imported lines stay as received.
CREATE TRIGGER trg_gl_batches_no_delete BEFORE DELETE ON bnk.gl_batches FOR EACH ROW EXECUTE FUNCTION bnk.fn_block_change();
CREATE TRIGGER trg_gl_batches_posted BEFORE UPDATE ON bnk.gl_batches FOR EACH ROW WHEN (OLD.status = 2) EXECUTE FUNCTION bnk.fn_block_change();
CREATE TRIGGER trg_gl_lines_frozen BEFORE UPDATE OR DELETE ON bnk.gl_lines FOR EACH ROW EXECUTE FUNCTION bnk.fn_block_change();
