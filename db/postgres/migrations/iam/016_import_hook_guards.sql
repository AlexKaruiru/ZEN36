-- Webhook guards (iam). Hand-written; reviewed by: Claude (triggers only, no data change).

-- 1) A webhook stays with its app and its list: its address is known outside.
CREATE OR REPLACE FUNCTION iam.fn_import_hook_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.app_id <> OLD.app_id OR NEW.target <> OLD.target THEN
        RAISE EXCEPTION 'Webhook % keeps its app and its list', OLD.name USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_import_hooks_rules BEFORE UPDATE ON iam.import_hooks FOR EACH ROW EXECUTE FUNCTION iam.fn_import_hook_rules();
CREATE TRIGGER trg_import_hooks_no_delete BEFORE DELETE ON iam.import_hooks FOR EACH ROW EXECUTE FUNCTION iam.fn_block_change();

-- 2) A delivery that is saved or dismissed is closed: never taken in again, and what was sent is gone.
CREATE OR REPLACE FUNCTION iam.fn_import_delivery_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.status IN ('Saved', 'Dismissed') OR NEW.hook_id <> OLD.hook_id OR NEW.delivery_key <> OLD.delivery_key OR NEW.received_at <> OLD.received_at THEN
        RAISE EXCEPTION 'Delivery % is closed', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_import_deliveries_rules BEFORE UPDATE ON iam.import_deliveries FOR EACH ROW EXECUTE FUNCTION iam.fn_import_delivery_rules();
CREATE TRIGGER trg_import_deliveries_no_delete BEFORE DELETE ON iam.import_deliveries FOR EACH ROW EXECUTE FUNCTION iam.fn_block_change();

ALTER TABLE iam.import_deliveries ADD CONSTRAINT ck_import_deliveries_body CHECK (status NOT IN ('Saved', 'Dismissed') OR body IS NULL);
