-- Connected app guards (iam). Hand-written; reviewed by: Claude (triggers only, no data change).

-- 1) An app keeps its code and its role: its work is recorded under the code, and the role is what was approved.
CREATE OR REPLACE FUNCTION iam.fn_connected_app_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code OR NEW.role_id <> OLD.role_id THEN
        RAISE EXCEPTION 'App % keeps its code and its role', OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_connected_apps_rules BEFORE UPDATE ON iam.connected_apps FOR EACH ROW EXECUTE FUNCTION iam.fn_connected_app_rules();
CREATE TRIGGER trg_connected_apps_no_delete BEFORE DELETE ON iam.connected_apps FOR EACH ROW EXECUTE FUNCTION iam.fn_block_change();

-- 2) A key only ever gets used or withdrawn (once); its hash, app and expiry never change.
CREATE OR REPLACE FUNCTION iam.fn_app_key_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.key_hash <> OLD.key_hash OR NEW.prefix <> OLD.prefix OR NEW.app_id <> OLD.app_id OR NEW.expires_at <> OLD.expires_at
        OR NEW.created_at <> OLD.created_at OR NEW.created_by <> OLD.created_by
        OR (OLD.revoked_at IS NOT NULL AND (NEW.revoked_at IS DISTINCT FROM OLD.revoked_at OR NEW.revoked_by IS DISTINCT FROM OLD.revoked_by)) THEN
        RAISE EXCEPTION 'Key % can only be withdrawn, once', OLD.prefix USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_app_keys_rules BEFORE UPDATE ON iam.app_keys FOR EACH ROW EXECUTE FUNCTION iam.fn_app_key_rules();
CREATE TRIGGER trg_app_keys_no_delete BEFORE DELETE ON iam.app_keys FOR EACH ROW EXECUTE FUNCTION iam.fn_block_change();
