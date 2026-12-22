-- Healthcare guards (hms). Hand-written; reviewed by: Claude (triggers only, no data change).
-- Medical records and billed visits are kept: notes and vitals as written, verified results, closed visits and invoices.

CREATE OR REPLACE FUNCTION hms.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on hms.% is not allowed: medical and billing records are kept', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) Master records are never deleted; the patient number and AR customer code never change.
CREATE OR REPLACE FUNCTION hms.fn_patient_keys() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.patient_no <> OLD.patient_no OR NEW.customer_code <> OLD.customer_code THEN
        RAISE EXCEPTION 'Patient % number and customer code cannot change', OLD.patient_no USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_patients_keys BEFORE UPDATE ON hms.patients FOR EACH ROW EXECUTE FUNCTION hms.fn_patient_keys();
CREATE TRIGGER trg_patients_no_delete BEFORE DELETE ON hms.patients FOR EACH ROW EXECUTE FUNCTION hms.fn_block_change();
CREATE TRIGGER trg_payers_no_delete BEFORE DELETE ON hms.payers FOR EACH ROW EXECUTE FUNCTION hms.fn_block_change();
CREATE TRIGGER trg_services_no_delete BEFORE DELETE ON hms.services FOR EACH ROW EXECUTE FUNCTION hms.fn_block_change();
CREATE TRIGGER trg_wards_no_delete BEFORE DELETE ON hms.wards FOR EACH ROW EXECUTE FUNCTION hms.fn_block_change();

-- 2) A closed (billed) visit never changes; visits are never deleted.
CREATE TRIGGER trg_visits_closed BEFORE UPDATE ON hms.visits FOR EACH ROW WHEN (OLD.closed_at IS NOT NULL) EXECUTE FUNCTION hms.fn_block_change();
CREATE TRIGGER trg_visits_no_delete BEFORE DELETE ON hms.visits FOR EACH ROW EXECUTE FUNCTION hms.fn_block_change();

-- 3) Notes and vitals stay as written (a correction is a new entry); diagnoses and orders are never deleted.
CREATE TRIGGER trg_clinical_notes_frozen BEFORE UPDATE OR DELETE ON hms.clinical_notes FOR EACH ROW EXECUTE FUNCTION hms.fn_block_change();
CREATE TRIGGER trg_vitals_frozen BEFORE UPDATE OR DELETE ON hms.vitals FOR EACH ROW EXECUTE FUNCTION hms.fn_block_change();
CREATE TRIGGER trg_diagnoses_no_delete BEFORE DELETE ON hms.diagnoses FOR EACH ROW EXECUTE FUNCTION hms.fn_block_change();
CREATE TRIGGER trg_orders_no_delete BEFORE DELETE ON hms.orders FOR EACH ROW EXECUTE FUNCTION hms.fn_block_change();

-- 4) A verified result, a dispensed or done order, and a cancelled one stay as they are.
CREATE TRIGGER trg_orders_finished BEFORE UPDATE ON hms.orders FOR EACH ROW WHEN (OLD.status IN (3, 4, 5, 6)) EXECUTE FUNCTION hms.fn_block_change();

-- 5) Charges never change; one goes only with its cancelled order while the visit is open.
CREATE OR REPLACE FUNCTION hms.fn_charge_delete() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.order_id IS NULL OR EXISTS (SELECT 1 FROM hms.visits v WHERE v.id = OLD.visit_id AND v.closed_at IS NOT NULL) THEN
        RAISE EXCEPTION 'A charge of a billed visit, or a bed charge, cannot be deleted' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END $$;

CREATE TRIGGER trg_charges_frozen BEFORE UPDATE ON hms.charges FOR EACH ROW EXECUTE FUNCTION hms.fn_block_change();
CREATE TRIGGER trg_charges_delete BEFORE DELETE ON hms.charges FOR EACH ROW EXECUTE FUNCTION hms.fn_charge_delete();

-- 6) Visit invoices: only the claim status, batch and submission date change; never deleted.
CREATE OR REPLACE FUNCTION hms.fn_visit_invoice_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF (NEW.visit_id, NEW.party, NEW.payer_code, NEW.invoice_number, NEW.amount, NEW.billed_on)
        IS DISTINCT FROM (OLD.visit_id, OLD.party, OLD.payer_code, OLD.invoice_number, OLD.amount, OLD.billed_on) THEN
        RAISE EXCEPTION 'Invoice % of a visit cannot change', OLD.invoice_number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_visit_invoices_rules BEFORE UPDATE ON hms.visit_invoices FOR EACH ROW EXECUTE FUNCTION hms.fn_visit_invoice_rules();
CREATE TRIGGER trg_visit_invoices_no_delete BEFORE DELETE ON hms.visit_invoices FOR EACH ROW EXECUTE FUNCTION hms.fn_block_change();
