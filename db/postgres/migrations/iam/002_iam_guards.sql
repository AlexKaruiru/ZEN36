-- IAM guards (iam). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The iam schema has its own copy of the block function: modules never depend on another module's schema.

CREATE OR REPLACE FUNCTION iam.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on iam.% is not allowed: identity records are kept for audit', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) A user keeps their user name; a role keeps its code (tokens, logs and approvals refer to them).
CREATE OR REPLACE FUNCTION iam.fn_user_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.user_name <> OLD.user_name THEN
        RAISE EXCEPTION 'User name % cannot change', OLD.user_name USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.activated_at IS NOT NULL AND NEW.activated_at IS DISTINCT FROM OLD.activated_at THEN
        RAISE EXCEPTION 'User % activation time cannot change', OLD.user_name USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_users_rules BEFORE UPDATE ON iam.users FOR EACH ROW EXECUTE FUNCTION iam.fn_user_rules();

CREATE OR REPLACE FUNCTION iam.fn_role_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code THEN
        RAISE EXCEPTION 'Role code % cannot change', OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_roles_rules BEFORE UPDATE ON iam.roles FOR EACH ROW EXECUTE FUNCTION iam.fn_role_rules();

-- 2) A refresh token only ever gets revoked (once); its hash, owner, family and expiry never change.
CREATE OR REPLACE FUNCTION iam.fn_refresh_token_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.token_hash <> OLD.token_hash OR NEW.user_id <> OLD.user_id OR NEW.family_id <> OLD.family_id
        OR NEW.expires_at <> OLD.expires_at OR NEW.created_at <> OLD.created_at
        OR (OLD.revoked_at IS NOT NULL AND (NEW.revoked_at IS DISTINCT FROM OLD.revoked_at OR NEW.revoke_reason IS DISTINCT FROM OLD.revoke_reason)) THEN
        RAISE EXCEPTION 'A refresh token can only be revoked, once' USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_refresh_tokens_rules BEFORE UPDATE ON iam.refresh_tokens FOR EACH ROW EXECUTE FUNCTION iam.fn_refresh_token_rules();

-- 3) Users, roles and credentials are never deleted (disable or soft-delete instead); the security log and password
--    history are append-only. Role/permission assignment rows are replaced on approval, so they may be deleted.
CREATE TRIGGER trg_users_no_delete BEFORE DELETE ON iam.users FOR EACH ROW EXECUTE FUNCTION iam.fn_block_change();
CREATE TRIGGER trg_roles_no_delete BEFORE DELETE ON iam.roles FOR EACH ROW EXECUTE FUNCTION iam.fn_block_change();
CREATE TRIGGER trg_user_credentials_no_delete BEFORE DELETE ON iam.user_credentials FOR EACH ROW EXECUTE FUNCTION iam.fn_block_change();
CREATE TRIGGER trg_refresh_tokens_no_delete BEFORE DELETE ON iam.refresh_tokens FOR EACH ROW EXECUTE FUNCTION iam.fn_block_change();
CREATE TRIGGER trg_security_events_frozen BEFORE UPDATE OR DELETE ON iam.security_events FOR EACH ROW EXECUTE FUNCTION iam.fn_block_change();
CREATE TRIGGER trg_password_history_frozen BEFORE UPDATE OR DELETE ON iam.password_history FOR EACH ROW EXECUTE FUNCTION iam.fn_block_change();
