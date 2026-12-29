-- Our clients (clients): guards. Hand-written; reviewed by: Claude (new tables only).

-- Each save of a client is kept as it was, and a client is never removed: it ends.
CREATE OR REPLACE FUNCTION clients.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on clients.% is not allowed: the history of clients is kept', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

CREATE TRIGGER trg_client_versions_no_change BEFORE UPDATE OR DELETE ON clients.client_versions FOR EACH ROW EXECUTE FUNCTION clients.fn_block_change();
CREATE TRIGGER trg_clients_no_delete BEFORE DELETE ON clients.clients FOR EACH ROW EXECUTE FUNCTION clients.fn_block_change();
