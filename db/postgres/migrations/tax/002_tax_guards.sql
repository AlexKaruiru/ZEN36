-- Tax guards (tax). Hand-written; reviewed by: Claude (triggers only, no data change).
-- Filed returns, certificates and documents sent to the tax authority are records the business must keep.

CREATE OR REPLACE FUNCTION tax.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on tax.% is not allowed: tax records are kept', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) An obligation keeps its code and kind (returns point at the code).
CREATE OR REPLACE FUNCTION tax.fn_obligation_keys() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code OR NEW.kind <> OLD.kind THEN
        RAISE EXCEPTION 'Obligation % code and kind cannot change', OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_obligations_keys BEFORE UPDATE ON tax.obligations FOR EACH ROW EXECUTE FUNCTION tax.fn_obligation_keys();
CREATE TRIGGER trg_obligations_no_delete BEFORE DELETE ON tax.obligations FOR EACH ROW EXECUTE FUNCTION tax.fn_block_change();

-- 2) A filed return keeps its figures and filing; only Filed -> Paid with the payment reference and date.
CREATE OR REPLACE FUNCTION tax.fn_return_filed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.obligation_code <> OLD.obligation_code OR NEW.year <> OLD.year OR NEW.month <> OLD.month THEN
        RAISE EXCEPTION 'A return keeps its obligation and period' USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.status <> 1 AND NOT (OLD.status = 2 AND NEW.status = 3
        AND (NEW.taxable_sales, NEW.zero_rated_sales, NEW.exempt_sales, NEW.output_tax, NEW.taxable_purchases, NEW.input_tax,
             NEW.withholding_credits, NEW.credit_brought_forward, NEW.payable, NEW.credit_carried_forward, NEW.acknowledgement_no, NEW.filed_at, NEW.filed_by)
         IS NOT DISTINCT FROM
            (OLD.taxable_sales, OLD.zero_rated_sales, OLD.exempt_sales, OLD.output_tax, OLD.taxable_purchases, OLD.input_tax,
             OLD.withholding_credits, OLD.credit_brought_forward, OLD.payable, OLD.credit_carried_forward, OLD.acknowledgement_no, OLD.filed_at, OLD.filed_by)) THEN
        RAISE EXCEPTION 'The % return for %-% is filed: it cannot change', OLD.obligation_code, OLD.year, OLD.month USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_returns_filed BEFORE UPDATE ON tax.returns FOR EACH ROW EXECUTE FUNCTION tax.fn_return_filed();
CREATE TRIGGER trg_returns_no_delete BEFORE DELETE ON tax.returns FOR EACH ROW EXECUTE FUNCTION tax.fn_block_change();

-- 3) Certificates never change; eTIMS documents are never deleted and a sent one never changes.
CREATE TRIGGER trg_withholding_certificates_frozen BEFORE UPDATE OR DELETE ON tax.withholding_certificates FOR EACH ROW EXECUTE FUNCTION tax.fn_block_change();
CREATE TRIGGER trg_etims_documents_no_delete BEFORE DELETE ON tax.etims_documents FOR EACH ROW EXECUTE FUNCTION tax.fn_block_change();
CREATE TRIGGER trg_etims_documents_sent BEFORE UPDATE ON tax.etims_documents FOR EACH ROW WHEN (OLD.status = 2) EXECUTE FUNCTION tax.fn_block_change();
