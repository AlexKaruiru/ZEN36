package com.zen36.desk.application;

import com.zen36.sharedkernel.Weekday;
import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.desk.application.DeskDtos.*;
import com.zen36.desk.domain.*;
import com.zen36.identity.contracts.UserDirectory;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import java.util.Comparator;
import java.util.List;
import java.util.Objects;
import java.util.Set;
import java.util.UUID;
import java.util.function.Function;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Categories, stages, severities and working hours. New deadlines hold for tickets made or re-graded afterwards. */
@Service
@Transactional
public class DeskSetupService {

    private static final int MAX_STAGES = 40;
    private static final int MAX_CLOSED_DAYS = 500;

    private final Store store;
    private final UserDirectory users;
    private final Live<DeskOptions> options;

    DeskSetupService(Store store, UserDirectory users, Live<DeskOptions> options) {
        this.store = store;
        this.users = users;
        this.options = options;
    }

    @Transactional(readOnly = true)
    public DeskChoicesDto choices() {
        return new DeskChoicesDto(users.activeUsers().stream().map(u -> new DeskPersonDto(u.userName(), u.displayName())).toList(), categories().stream().filter(DeskCategoryDto::isActive).toList(),
            severities(), options.get().maxFileMegabytes());
    }

    /** With an outside sign-in provider there is no list to check against. */
    void checkKnown(String userName) {
        var known = users.activeUsers();
        if (!known.isEmpty() && known.stream().noneMatch(u -> u.userName().equalsIgnoreCase(clean(userName)))) {
            throw DeskErrors.invalid("'" + userName + "' is not a user who can sign in.").toException();
        }
    }

    WorkingCalendar calendar() { return new WorkingCalendar(workingDays(), closedDays().stream().map(ClosedDay::getDate).toList(), options.get().clock()); }

    private List<WorkingDay> workingDays() { return store.list(WorkingDay.class, "select d from WorkingDay d"); }

    private List<ClosedDay> closedDays() { return store.list(ClosedDay.class, "select d from ClosedDay d order by d.date"); }

    @Transactional(readOnly = true)
    public List<DeskCategoryDto> categories() {
        return store.list(TicketCategory.class, "select c from TicketCategory c").stream().map(DeskCategoryDto::of).sorted(Comparator.comparing(DeskCategoryDto::name, String.CASE_INSENSITIVE_ORDER)).toList();
    }

    /** id null: a new one. */
    public DeskCategoryDto saveCategory(UUID id, DeskCategoryRequest r) {
        var category = id == null ? new TicketCategory(r.name(), r.escalateTo()) : store.find(TicketCategory.class, id);
        if (category == null) {
            throw DeskErrors.notFound("The category").toException();
        }
        category.change(r.name(), r.escalateTo(), r.inUse());
        if (r.inUse()) {
            checkKnown(r.escalateTo());
        }
        if (id == null) {
            store.add(category);
        }
        store.flushOr(DeskErrors.exists("Category '" + category.getName() + "'"));
        return DeskCategoryDto.of(category);
    }

    /** In their order, those out of use too. */
    List<TicketStage> orderedStages() { return store.list(TicketStage.class, "select s from TicketStage s order by s.position"); }

    @Transactional(readOnly = true)
    public List<TicketStageDto> stages() { return orderedStages().stream().map(TicketStageDto::of).toList(); }

    /** All of them in the order wanted. None can be left out: tickets stand or stood there, so it goes out of use instead. */
    public List<TicketStageDto> setStages(List<TicketStageRequest> wanted) {
        if (wanted.size() > MAX_STAGES || wanted.stream().anyMatch(w -> clean(w.name()) == null || longer(w.name(), TicketStage.MAX_NAME) || w.kind() == null)
            || wanted.stream().map(w -> w.name().strip().toLowerCase()).distinct().count() != wanted.size()) {
            throw DeskErrors.invalid("Each stage needs its own name of up to " + TicketStage.MAX_NAME + " characters, and there can be " + MAX_STAGES + ".").toException();
        }
        if (!wanted.stream().filter(TicketStageRequest::inUse).map(TicketStageRequest::kind).collect(Collectors.toSet())
            .containsAll(Set.of(StageKind.New, StageKind.InProgress, StageKind.Solved, StageKind.Closed))) {
            throw DeskErrors.invalid("Keep at least one stage in use for new, in progress, solved and closed.").toException();
        }
        var known = store.lockList(TicketStage.class, "select s from TicketStage s order by s.id").stream().collect(Collectors.toMap(TicketStage::getId, Function.identity()));
        var ids = wanted.stream().map(TicketStageRequest::id).filter(Objects::nonNull).toList();
        if (ids.size() != known.size() || !known.keySet().equals(Set.copyOf(ids))) {
            throw DeskErrors.BUSY.toException(); // someone added one meanwhile
        }
        for (var i = 0; i < wanted.size(); i++) {
            var w = wanted.get(i);
            var stage = w.id() == null ? null : known.get(w.id());
            if (stage == null) {
                store.add(new TicketStage(w.name().strip(), w.kind(), i + 1, w.inUse()));
            } else if (stage.getKind() != w.kind()) {
                throw DeskErrors.invalid("What a stage means cannot change. Add a new one and take this one out of use.").toException();
            } else {
                stage.change(w.name().strip(), i + 1, w.inUse());
            }
        }
        store.flush();
        return stages();
    }

    SeverityLevel level(Severity severity) { return store.first(SeverityLevel.class, "select s from SeverityLevel s where s.severity = ?1", severity); }

    @Transactional(readOnly = true)
    public List<SeverityLevelDto> severities() {
        return store.list(SeverityLevel.class, "select s from SeverityLevel s").stream().sorted(Comparator.comparing(SeverityLevel::getSeverity).reversed()).map(SeverityLevelDto::of).toList();
    }

    public SeverityLevelDto setSeverity(Severity severity, SeverityLevelRequest r) {
        var level = level(severity);
        if (level == null) {
            throw DeskErrors.notFound("The severity").toException();
        }
        level.change(r.meaning(), r.answerHours(), r.resolveHours());
        store.flush();
        return SeverityLevelDto.of(level);
    }

    @Transactional(readOnly = true)
    public WorkingHoursDto workingHours() {
        var offset = options.get().utcOffset();
        var zone = String.format("UTC%s%02d:%02d", offset.isNegative() ? "-" : "+", offset.abs().toHours(), offset.abs().toMinutesPart());
        return new WorkingHoursDto(zone, workingDays().stream().sorted(Comparator.comparing(d -> (d.getDay().ordinal() + 6) % 7)) // Monday first
            .map(d -> new WorkingDayDto(d.getDay(), d.getFromTime(), d.getToTime())).toList(), closedDays().stream().map(d -> new ClosedDayDto(d.getDate(), d.getName())).toList());
    }

    /** The whole week and all closed days, as they shall be. */
    public WorkingHoursDto setWorkingHours(WorkingHoursRequest r) {
        if (r.days() == null || r.days().size() != Weekday.values().length || r.days().stream().map(WorkingDayDto::day).filter(Objects::nonNull).distinct().count() != Weekday.values().length
            || r.days().stream().allMatch(d -> d.from() == null)) {
            throw DeskErrors.invalid("Give each day of the week once, with working hours on at least one.").toException();
        }
        if (r.closedDays() == null || r.closedDays().size() > MAX_CLOSED_DAYS || r.closedDays().stream().map(ClosedDayDto::date).filter(Objects::nonNull).distinct().count() != r.closedDays().size()) {
            throw DeskErrors.invalid("A closed day is in the list twice, or there are more than " + MAX_CLOSED_DAYS + ".").toException();
        }
        var days = workingDays().stream().collect(Collectors.toMap(WorkingDay::getDay, Function.identity()));
        for (var d : r.days()) {
            if (!days.containsKey(d.day())) {
                throw DeskErrors.notFound("The day").toException();
            }
            days.get(d.day()).set(d.from(), d.to());
        }
        var old = closedDays().stream().collect(Collectors.toMap(ClosedDay::getDate, Function.identity(), (a, b) -> a));
        for (var wanted : r.closedDays()) {
            var had = old.get(wanted.date());
            if (had != null && had.getName().equals(clean(wanted.name()))) {
                old.remove(wanted.date());
            } else {
                store.add(new ClosedDay(wanted.date(), wanted.name()));
            }
        }
        old.values().forEach(store::remove);
        store.flush();
        return workingHours();
    }
}
