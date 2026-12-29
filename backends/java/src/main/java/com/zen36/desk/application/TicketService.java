package com.zen36.desk.application;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.desk.application.DeskDtos.*;
import com.zen36.desk.domain.*;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.sharedkernel.Error.DomainException;
import com.zen36.sharedkernel.Ids;
import java.io.InputStream;
import java.nio.file.Path;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.function.Predicate;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.transaction.support.TransactionSynchronization;
import org.springframework.transaction.support.TransactionSynchronizationManager;

/**
 * Tickets between staff. Whoever made one, has or had it, or stands behind its category sees it; the others need desk.tickets.manage_all.
 * Who may do what is decided in rights, the same for the buttons and the calls.
 */
// Not yet: waiting for someone else (the clock runs on), watching without being assigned, editing a comment.
@Service
@Transactional
public class TicketService {

    public static final String USE = "desk.tickets.use";
    public static final String MANAGE_ALL = "desk.tickets.manage_all";

    private static final int MAX_LIST = 1000;
    private static final long MEGABYTE = 1024L * 1024L;

    /** A file as it comes in. */
    public record Upload(String fileName, String contentType, long size, InputStream content) { }

    /** A file as it goes out. */
    public record Download(Path content, String contentType, String fileName) { }

    private record Found(Ticket ticket, TicketCategory category) { }

    private final Store store;
    private final DocumentNumbers numbers;
    private final DeskSetupService setup;
    private final TicketFileStore files;
    private final Live<DeskOptions> options;

    TicketService(Store store, DocumentNumbers numbers, DeskSetupService setup, TicketFileStore files, Live<DeskOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.setup = setup;
        this.files = files;
        this.options = options;
    }

    @Transactional(readOnly = true)
    public List<StaffTicketSummaryDto> list(boolean withClosed) {
        var names = store.list(TicketCategory.class, "select c from TicketCategory c").stream().collect(Collectors.toMap(TicketCategory::getId, TicketCategory::getName));
        var stages = setup.orderedStages().stream().collect(Collectors.toMap(TicketStage::getId, TicketStage::getName));
        var now = now();
        return visible(withClosed).stream().map(t -> new StaffTicketSummaryDto(t.getId(), t.getNumber(), t.getTitle(), names.getOrDefault(t.getCategoryId(), ""), t.getSeverity(), t.getStatus(),
            stages.get(t.getStageId()), t.getCreatedBy(), t.getAssignedTo(), t.getOpenedAt(), t.getAnswerBy(), t.getDueAt(), t.getAnsweredAt(), t.getResolvedAt(), t.isLate(now), t.getEscalatedAt() != null)).toList();
    }

    private List<Ticket> visible(boolean withClosed) {
        var query = "select t from StaffTicket t where (t.status <> ?1 or t.status = ?2)";
        var last = " order by t.openedAt desc, t.id desc";
        var closed = withClosed ? TicketStatus.Closed : TicketStatus.Open;
        if (seesAll()) {
            return store.top(Ticket.class, MAX_LIST, query + last, TicketStatus.Closed, closed);
        }
        return store.top(Ticket.class, MAX_LIST, query + " and (lower(t.createdBy) = ?3 or t.assignedTo = ?3 or exists (select 1 from StaffTicketEvent e where e.parent = t and e.kind in (?4, ?5) and e.toValue = ?3)"
            + " or exists (select 1 from TicketCategory c where c.id = t.categoryId and c.escalateTo = ?3))" + last, TicketStatus.Closed, closed, me(), TicketEventKind.Created, TicketEventKind.Assigned);
    }

    @Transactional(readOnly = true)
    public StaffTicketDto get(UUID id) { return dto(find(id)); }

    public StaffTicketDto create(StaffTicketRequest r) {
        var category = store.find(TicketCategory.class, r.categoryId());
        var level = setup.level(r.severity());
        if (category == null || !category.isActive() || level == null) {
            throw badChoice();
        }
        var person = clean(r.assignedTo());
        if (person != null) {
            setup.checkKnown(person);
        }
        var ticket = new Ticket(numbers.nextOf("desk.ticket_numbers", "ST"), r.title(), r.description(), category.getId(), level, person, me(), now(), setup.calendar(),
            first(setup.orderedStages(), person == null ? StageKind.New : StageKind.Assigned));
        store.add(ticket);
        store.flush();
        return dto(new Found(ticket, category));
    }

    private static DomainException badChoice() { return DeskErrors.invalid("Choose a category that is in use and a severity.").toException(); }

    public StaffTicketDto edit(UUID id, StaffTicketRequest r) {
        var ticket = change(id, StaffTicketRightsDto::edit).ticket();
        // A category that went out of use stays on the tickets that have it.
        var category = store.find(TicketCategory.class, r.categoryId());
        var level = setup.level(r.severity());
        if (category == null || !category.isActive() && !category.getId().equals(ticket.getCategoryId()) || level == null) {
            throw badChoice();
        }
        ticket.edit(r.title(), r.description(), category.getId(), level, me(), now(), setup.calendar());
        return saved(id);
    }

    public StaffTicketDto assign(UUID id, AssignStaffTicketRequest r) {
        var ticket = change(id, StaffTicketRightsDto::assign).ticket();
        setup.checkKnown(r.assignedTo());
        ticket.assign(r.assignedTo(), r.note(), me(), now(), first(setup.orderedStages(), StageKind.Assigned));
        return saved(id);
    }

    public StaffTicketDto move(UUID id, MoveStaffTicketRequest r) {
        var found = lock(id);
        var ticket = found.ticket();
        var stages = setup.orderedStages();
        var to = stages.stream().filter(s -> s.getId().equals(r.stageId())).findFirst().orElseThrow(() -> DeskErrors.notFound("The stage").toException());
        if (ticket.canGoTo(to.getKind()) && !mayMove(ticket, found.category(), to.getKind())) {
            throw notTheirs();
        }
        ticket.move(stageOf(ticket, stages), to, r.text(), me(), now(), setup.calendar());
        return saved(id);
    }

    /** Everyone who sees it may comment. */
    public StaffTicketCommentDto comment(UUID id, String text) {
        var comment = lock(id).ticket().comment(text, me(), now(), setup.calendar());
        store.flush();
        return StaffTicketCommentDto.of(comment);
    }

    /** It disappears from every list; what happened to it stays in the database. */
    public void delete(UUID id) {
        lock(id).ticket().delete(me(), now());
        store.flush();
    }

    /** commentId: the user's own comment it goes with; null = the ticket itself. */
    public StaffTicketFileDto addFile(UUID id, UUID commentId, Upload upload) {
        var o = options.get();
        if (!files.isReady()) {
            throw DeskErrors.invalid("Files cannot be kept yet: no folder is set (Desk:StoragePath).").toException();
        }
        var name = upload.fileName() == null ? "" : upload.fileName().strip().toLowerCase();
        if (o.blockedExtensions().stream().anyMatch(e -> name.endsWith(e.toLowerCase()))) {
            throw DeskErrors.invalid("Programs and scripts are not accepted.").toException();
        }
        find(id);
        if (upload.size() > o.maxFileMegabytes() * MEGABYTE) {
            throw DeskErrors.invalid("The file is larger than " + o.maxFileMegabytes() + " MB.").toException();
        }
        if (upload.size() == 0) {
            throw DeskErrors.invalid("The file is empty.").toException();
        }
        var fileId = Ids.newId();
        after(committed -> {
            if (!committed) {
                files.delete(fileId);
            }
        });
        files.save(fileId, upload.content()); // before the ticket is locked: it can take a while
        var ticket = lock(id).ticket();
        var file = ticket.addFile(fileId, upload.fileName(), upload.contentType(), upload.size(), commentId, me(), now());
        store.flush();
        return dto(file, ticket);
    }

    @Transactional(readOnly = true)
    public Download file(UUID id, UUID fileId) {
        var file = find(id).ticket().getFiles().stream().filter(f -> f.getId().equals(fileId)).findFirst().orElseThrow(TicketService::noFile);
        var content = files.open(fileId);
        if (content == null) {
            throw noFile();
        }
        return new Download(content, file.getContentType(), file.getFileName());
    }

    /** Only whoever added it. */
    public void removeFile(UUID id, UUID fileId) {
        var ticket = lock(id).ticket();
        var file = ticket.getFiles().stream().filter(f -> f.getId().equals(fileId)).findFirst().orElseThrow(TicketService::noFile);
        if (!file.getAddedBy().equals(me())) {
            throw DeskErrors.notAllowed("Only the person who added a file can remove it.").toException();
        }
        ticket.removeFile(file, me(), now());
        store.flush();
        after(committed -> {
            if (committed) {
                files.delete(fileId);
            }
        });
    }

    private static DomainException noFile() { return DeskErrors.notFound("The file").toException(); }

    /** The folder is not part of the transaction: it follows what became of it. */
    private static void after(Consumer<Boolean> step) {
        TransactionSynchronizationManager.registerSynchronization(new TransactionSynchronization() {
            @Override
            public void afterCompletion(int status) { step.accept(status == STATUS_COMMITTED); }
        });
    }

    private static DomainException notTheirs() { return DeskErrors.notAllowed("This step is for other people on the ticket.").toException(); }

    /** The first in use that means this. A client without a stage for assigned ones uses the one for new ones. */
    static TicketStage first(List<TicketStage> stages, StageKind kind) {
        return Stream.of(kind, StageKind.New).flatMap(k -> stages.stream().filter(s -> s.isActive() && s.getKind() == k)).findFirst().orElseThrow();
    }

    static TicketStage stageOf(Ticket ticket, List<TicketStage> stages) { return stages.stream().filter(s -> s.getId().equals(ticket.getStageId())).findFirst().orElseThrow(); }

    private static OffsetDateTime now() { return OffsetDateTime.now(ZoneOffset.UTC); }

    private static String me() { return CurrentUser.userName().toLowerCase(); }

    private static boolean isMe(String name) { return me().equalsIgnoreCase(name); }

    private static boolean seesAll() { return CurrentUser.get().has(MANAGE_ALL); }

    private Found find(UUID id) { return visible(store.find(Ticket.class, id)); }

    /** Its row locked and read again: the next one waits, and then sees this change. */
    private Found lock(UUID id) { return visible(store.lock(Ticket.class, id)); }

    private Found visible(Ticket t) {
        if (t != null && !t.isDeleted()) {
            var category = store.find(TicketCategory.class, t.getCategoryId());
            if (seesAll() || isMe(t.getCreatedBy()) || isMe(t.getAssignedTo()) || isMe(category.getEscalateTo())
                || t.getEvents().stream().anyMatch(e -> (e.getKind() == TicketEventKind.Created || e.getKind() == TicketEventKind.Assigned) && isMe(e.getToValue()))) {
                return new Found(t, category);
            }
        }
        throw DeskErrors.notFound("The ticket").toException();
    }

    private Found change(UUID id, Predicate<StaffTicketRightsDto> may) {
        var found = lock(id);
        if (!may.test(rights(found, false))) {
            // Late, or not theirs: two different answers.
            throw may.test(rights(found, true)) ? DeskErrors.status(found.ticket().getNumber(), found.ticket().getStatus()).toException() : notTheirs();
        }
        return found;
    }

    private StaffTicketDto saved(UUID id) {
        store.flush();
        return get(id);
    }

    private static StaffTicketRightsDto rights(Found found, boolean anyStatus) {
        var t = found.ticket();
        var maker = isMe(t.getCreatedBy());
        var open = anyStatus || t.isOpen();
        return new StaffTicketRightsDto(open && (maker || seesAll()),
            (open || t.getStatus() == TicketStatus.Testing) && (maker || isMe(t.getAssignedTo()) || isMe(found.category().getEscalateTo()) || seesAll()), open && t.mayDelete());
    }

    /** For a stage the ticket can come to at all. */
    private static boolean mayMove(Ticket t, TicketCategory category, StageKind to) {
        if (seesAll() && t.getStatus() != TicketStatus.Open) {
            return true;
        }
        var maker = isMe(t.getCreatedBy());
        var has = isMe(t.getAssignedTo());
        var behind = isMe(category.getEscalateTo());
        return switch (to) {
            case New, Assigned -> maker || has || behind || seesAll();
            case InProgress, Reopened -> {
                if (!t.isOpen()) {
                    yield maker || has && t.getStatus() == TicketStatus.Testing;
                }
                yield has || behind && t.getStatus() != TicketStatus.Open; // starting is a promise: nobody makes it for someone else
            }
            case Closed -> maker;
            case Solved, Testing -> has || behind || seesAll() || maker && !t.isOpen();
        };
    }

    private StaffTicketDto dto(Found found) {
        var t = found.ticket();
        var c = found.category();
        var stages = setup.orderedStages();
        return new StaffTicketDto(t.getId(), t.getNumber(), t.getTitle(), t.getDescription(), c.getId(), c.getName(), c.getEscalateTo(), t.getSeverity(), t.getStatus(), stageOf(t, stages).getName(),
            t.getCreatedBy(), t.getAssignedTo(), t.getOpenedAt(), t.getAnswerBy(), t.getDueAt(), t.getAnsweredAt(), t.getResolvedAt(), t.getResolvedBy(), t.getResolution(), t.isLate(now()), t.getEscalatedAt() != null,
            t.getComments().stream().sorted(Comparator.comparing(TicketComment::getWrittenAt)).map(StaffTicketCommentDto::of).toList(),
            t.getFiles().stream().sorted(Comparator.comparing(TicketFile::getAddedAt)).map(f -> dto(f, t)).toList(),
            t.getEvents().stream().sorted(Comparator.comparing(TicketEvent::getDoneAt).thenComparing(e -> e.getId().toString())).map(StaffTicketEventDto::of).toList(), rights(found, false),
            stages.stream().filter(s -> s.isActive() && !s.getId().equals(t.getStageId()) && t.canGoTo(s.getKind()) && mayMove(t, c, s.getKind()))
                .map(s -> new StaffTicketMoveDto(s.getId(), s.getName(), s.getKind())).toList());
    }

    private static StaffTicketFileDto dto(TicketFile f, Ticket t) {
        return new StaffTicketFileDto(f.getId(), f.getCommentId(), f.getFileName(), f.getSizeBytes(), f.getAddedBy(), f.getAddedAt(), t.getStatus() != TicketStatus.Closed && f.getAddedBy().equals(me()));
    }
}
