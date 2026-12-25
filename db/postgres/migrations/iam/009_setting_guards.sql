-- Setting change guards (iam). Hand-written; reviewed by: Claude (triggers only, no data change).

-- A decided change is history: it stays as it was entered and decided. The last approved one of a key is what applies.
CREATE OR REPLACE FUNCTION iam.fn_setting_change_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.status <> 'Pending' OR OLD.is_deleted THEN
        RAISE EXCEPTION 'Setting change % is decided and cannot change', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    IF NEW.key <> OLD.key THEN
        RAISE EXCEPTION 'Setting change % cannot move to another setting', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_setting_changes_rules BEFORE UPDATE ON iam.setting_changes FOR EACH ROW EXECUTE FUNCTION iam.fn_setting_change_rules();
CREATE TRIGGER trg_setting_changes_no_delete BEFORE DELETE ON iam.setting_changes FOR EACH ROW EXECUTE FUNCTION iam.fn_block_change();
