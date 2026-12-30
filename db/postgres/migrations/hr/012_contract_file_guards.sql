-- Contract templates and signed copies (hr): guard. Hand-written; reviewed by: Claude (trigger only).

-- A paper is added or removed, never exchanged for another. The audit log keeps what was removed.
CREATE TRIGGER trg_contract_files_no_update BEFORE UPDATE ON hr.contract_files FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
