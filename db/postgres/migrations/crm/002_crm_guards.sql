-- CRM guards (crm). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The crm schema has its own copy of the block function: modules never depend on another module's schema.

CREATE OR REPLACE FUNCTION crm.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on crm.% is not allowed: CRM history is kept', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) Leads keep their number; a converted or disqualified lead does not change.
CREATE OR REPLACE FUNCTION crm.fn_lead_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR OLD.status IN ('Converted', 'Disqualified') THEN
        RAISE EXCEPTION 'Lead % is closed or its number changed', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_leads_rules BEFORE UPDATE ON crm.leads FOR EACH ROW EXECUTE FUNCTION crm.fn_lead_rules();

-- 2) Opportunities keep their number and account; a won or lost opportunity does not change.
CREATE OR REPLACE FUNCTION crm.fn_opportunity_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.account_id <> OLD.account_id OR OLD.stage IN ('Won', 'Lost') THEN
        RAISE EXCEPTION 'Opportunity % is closed, or its number/account changed', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_opportunities_rules BEFORE UPDATE ON crm.opportunities FOR EACH ROW EXECUTE FUNCTION crm.fn_opportunity_rules();

-- 3) Tickets keep their number, opened time and resolve-by time; a closed ticket does not change.
CREATE OR REPLACE FUNCTION crm.fn_ticket_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.opened_at <> OLD.opened_at OR NEW.due_at <> OLD.due_at OR OLD.status = 'Closed' THEN
        RAISE EXCEPTION 'Ticket % is closed, or its number/times changed', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_tickets_rules BEFORE UPDATE ON crm.tickets FOR EACH ROW EXECUTE FUNCTION crm.fn_ticket_rules();

-- 4) A done activity does not change.
CREATE OR REPLACE FUNCTION crm.fn_activity_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.done_on IS NOT NULL THEN
        RAISE EXCEPTION 'Activity % is done and cannot change', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_activities_rules BEFORE UPDATE ON crm.activities FOR EACH ROW EXECUTE FUNCTION crm.fn_activity_rules();

-- 5) Nothing is deleted; stage history and ticket comments never change.
CREATE TRIGGER trg_accounts_no_delete BEFORE DELETE ON crm.accounts FOR EACH ROW EXECUTE FUNCTION crm.fn_block_change();
CREATE TRIGGER trg_contacts_no_delete BEFORE DELETE ON crm.contacts FOR EACH ROW EXECUTE FUNCTION crm.fn_block_change();
CREATE TRIGGER trg_leads_no_delete BEFORE DELETE ON crm.leads FOR EACH ROW EXECUTE FUNCTION crm.fn_block_change();
CREATE TRIGGER trg_opportunities_no_delete BEFORE DELETE ON crm.opportunities FOR EACH ROW EXECUTE FUNCTION crm.fn_block_change();
CREATE TRIGGER trg_activities_no_delete BEFORE DELETE ON crm.activities FOR EACH ROW EXECUTE FUNCTION crm.fn_block_change();
CREATE TRIGGER trg_tickets_no_delete BEFORE DELETE ON crm.tickets FOR EACH ROW EXECUTE FUNCTION crm.fn_block_change();
CREATE TRIGGER trg_opportunity_stage_changes_frozen BEFORE UPDATE OR DELETE ON crm.opportunity_stage_changes FOR EACH ROW EXECUTE FUNCTION crm.fn_block_change();
CREATE TRIGGER trg_ticket_comments_frozen BEFORE UPDATE OR DELETE ON crm.ticket_comments FOR EACH ROW EXECUTE FUNCTION crm.fn_block_change();
