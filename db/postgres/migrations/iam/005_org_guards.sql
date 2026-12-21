-- Organisation guards (iam). Hand-written; reviewed by: Claude (triggers only, no data change).

-- An organisation unit keeps its code, kind and place in the tree (records in other modules keep the code);
-- switch it off instead of deleting it. Scope rows may be deleted: they are replaced when a user's units change.
CREATE OR REPLACE FUNCTION iam.fn_org_unit_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code OR NEW.kind <> OLD.kind OR NEW.parent_id IS DISTINCT FROM OLD.parent_id THEN
        RAISE EXCEPTION 'Organisation unit % cannot change its code, kind or parent', OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_org_units_rules BEFORE UPDATE ON iam.org_units FOR EACH ROW EXECUTE FUNCTION iam.fn_org_unit_rules();
CREATE TRIGGER trg_org_units_no_delete BEFORE DELETE ON iam.org_units FOR EACH ROW EXECUTE FUNCTION iam.fn_block_change();
