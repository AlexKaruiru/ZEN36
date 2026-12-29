-- Leave and attendance (hr): guards and the first working week. Hand-written; reviewed by: Claude (triggers and new rows only).

-- 1) Leave is entered once: only its approval and its cancelling change. Cancelled stays cancelled.
CREATE OR REPLACE FUNCTION hr.fn_leave_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.cancelled_at IS NOT NULL THEN
        RAISE EXCEPTION '% is cancelled and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF (NEW.number, NEW.employee_id, NEW.type_id, NEW.from_date, NEW.to_date, NEW.portion, NEW.days)
       IS DISTINCT FROM (OLD.number, OLD.employee_id, OLD.type_id, OLD.from_date, OLD.to_date, OLD.portion, OLD.days) THEN
        RAISE EXCEPTION 'What % asks for cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_leave_requests_fixed BEFORE UPDATE ON hr.leave_requests FOR EACH ROW EXECUTE FUNCTION hr.fn_leave_fixed();

-- 2) Days given or taken by hand stay as entered; only a carry-over is worked out again.
CREATE OR REPLACE FUNCTION hr.fn_leave_adjustment_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT OLD.is_carry_over OR (NEW.employee_id, NEW.type_id, NEW.year, NEW.is_carry_over)
       IS DISTINCT FROM (OLD.employee_id, OLD.type_id, OLD.year, OLD.is_carry_over) THEN
        RAISE EXCEPTION 'A leave adjustment cannot change: enter another one' USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_leave_adjustments_fixed BEFORE UPDATE ON hr.leave_adjustments FOR EACH ROW EXECUTE FUNCTION hr.fn_leave_adjustment_fixed();

-- 3) A clocking is never rewritten: it can be taken out once, with who and why.
CREATE OR REPLACE FUNCTION hr.fn_clock_event_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.voided_at IS NOT NULL OR NEW.voided_at IS NULL OR (NEW.employee_id, NEW.day, NEW.clocked_at, NEW.direction, NEW.method, NEW.place_id, NEW.device_id,
        NEW.external_id, NEW.latitude, NEW.longitude, NEW.accuracy_meters, NEW.distance_meters, NEW.note)
       IS DISTINCT FROM (OLD.employee_id, OLD.day, OLD.clocked_at, OLD.direction, OLD.method, OLD.place_id, OLD.device_id,
        OLD.external_id, OLD.latitude, OLD.longitude, OLD.accuracy_meters, OLD.distance_meters, OLD.note) THEN
        RAISE EXCEPTION 'A clocking cannot change' USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_clock_events_fixed BEFORE UPDATE ON hr.clock_events FOR EACH ROW EXECUTE FUNCTION hr.fn_clock_event_fixed();

-- 4) Nothing of this is deleted. Holidays and marks may be: the audit log has them.
CREATE TRIGGER trg_leave_requests_no_delete BEFORE DELETE ON hr.leave_requests FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
CREATE TRIGGER trg_leave_adjustments_no_delete BEFORE DELETE ON hr.leave_adjustments FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
CREATE TRIGGER trg_leave_types_no_delete BEFORE DELETE ON hr.leave_types FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
CREATE TRIGGER trg_leave_types_code_fixed BEFORE UPDATE ON hr.leave_types FOR EACH ROW EXECUTE FUNCTION hr.fn_code_fixed();
CREATE TRIGGER trg_clock_events_no_delete BEFORE DELETE ON hr.clock_events FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
CREATE TRIGGER trg_work_places_no_delete BEFORE DELETE ON hr.work_places FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
CREATE TRIGGER trg_clock_devices_no_delete BEFORE DELETE ON hr.clock_devices FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();

-- 5) Monday to Friday, 08:00 to 17:00. Changed on the set-up screen.
INSERT INTO hr.work_days (id, day, from_time, to_time, created_by, created_at)
SELECT gen_random_uuid(), d, CASE WHEN d IN ('Saturday', 'Sunday') THEN NULL ELSE time '08:00' END, CASE WHEN d IN ('Saturday', 'Sunday') THEN NULL ELSE time '17:00' END, 'system:setup', now()
FROM unnest(ARRAY['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']) AS d;
