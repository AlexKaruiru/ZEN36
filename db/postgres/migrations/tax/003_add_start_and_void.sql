-- AddStartAndVoid (tax). Reviewed by: Claude (new empty columns only, no data change).
-- The first month an obligation is filed for, and voiding a certificate that was entered wrongly.

ALTER TABLE tax.obligations ADD starts_on date;

ALTER TABLE tax.withholding_certificates ADD voided_by character varying(100);
ALTER TABLE tax.withholding_certificates ADD voided_at timestamp with time zone;
ALTER TABLE tax.withholding_certificates ADD void_reason character varying(200);

-- A voided certificate frees its number, so the right one can be entered.
DROP INDEX tax.ix_withholding_certificates_direction_certificate_no;
CREATE UNIQUE INDEX ix_withholding_certificates_direction_certificate_no ON tax.withholding_certificates (direction, certificate_no) WHERE voided_at IS NULL;

-- Certificates still never change, but one that counts may be voided, once, with who, when and why.
CREATE OR REPLACE FUNCTION tax.fn_certificate_void_only() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.voided_at IS NULL AND NEW.voided_at IS NOT NULL AND NEW.voided_by IS NOT NULL AND NEW.void_reason IS NOT NULL
        AND to_jsonb(NEW) - ARRAY['voided_by', 'voided_at', 'void_reason', 'modified_by', 'modified_at']
          = to_jsonb(OLD) - ARRAY['voided_by', 'voided_at', 'void_reason', 'modified_by', 'modified_at'] THEN
        RETURN NEW;
    END IF;
    RAISE EXCEPTION 'Certificate % cannot change: it can only be voided', OLD.certificate_no USING ERRCODE = 'restrict_violation';
END $$;

DROP TRIGGER trg_withholding_certificates_frozen ON tax.withholding_certificates;
CREATE TRIGGER trg_withholding_certificates_no_delete BEFORE DELETE ON tax.withholding_certificates FOR EACH ROW EXECUTE FUNCTION tax.fn_block_change();
CREATE TRIGGER trg_withholding_certificates_void_only BEFORE UPDATE ON tax.withholding_certificates FOR EACH ROW EXECUTE FUNCTION tax.fn_certificate_void_only();
