package com.zen36.education.api;

import com.zen36.infrastructure.api.RowImport;
import com.zen36.education.application.*;
import com.zen36.education.application.SchoolDtos.*;
import com.zen36.infrastructure.security.RequirePermission;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** The school routes of the contract. */
public final class EducationControllers {

    private EducationControllers() { }

    @RestController
    @RequestMapping("/api/v1/edu")
    public static class SchoolSetup {

        private final SchoolSetupService setup;

        public SchoolSetup(SchoolSetupService setup) { this.setup = setup; }

        @GetMapping("/terms")
        @RequirePermission({"edu.students.view", "edu.setup.manage", "edu.results.view", "edu.marks.enter", "edu.exams.manage", "edu.fees.manage", "edu.fees.bill", "edu.duty.manage", "edu.boarding.manage", "edu.timetable.manage", "edu.attendance.take"})
        public List<TermDto> terms() { return setup.listTerms(); }

        @PostMapping("/terms")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edu.setup.manage")
        public TermDto createTerm(@Valid @RequestBody CreateTermRequest request) { return setup.createTerm(request); }

        @GetMapping("/grades")
        @RequirePermission({"edu.students.view", "edu.setup.manage", "edu.results.view", "edu.marks.enter", "edu.exams.manage", "edu.fees.manage", "edu.fees.bill", "edu.duty.manage", "edu.boarding.manage", "edu.timetable.manage", "edu.attendance.take"})
        public List<GradeDto> grades() { return setup.listGrades(); }

        @PostMapping("/grades")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edu.setup.manage")
        public GradeDto createGrade(@Valid @RequestBody CreateGradeRequest request) { return setup.createGrade(request); }

        @PostMapping("/streams")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edu.setup.manage")
        public StreamDto createStream(@Valid @RequestBody CreateStreamRequest request) { return setup.createStream(request); }

        @GetMapping("/subjects")
        @RequirePermission({"edu.students.view", "edu.setup.manage", "edu.results.view", "edu.marks.enter", "edu.exams.manage", "edu.fees.manage", "edu.fees.bill", "edu.duty.manage", "edu.boarding.manage", "edu.timetable.manage", "edu.attendance.take"})
        public List<SubjectDto> subjects() { return setup.listSubjects(); }

        @PostMapping("/subjects")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edu.setup.manage")
        public SubjectDto createSubject(@Valid @RequestBody CreateSubjectRequest request) { return setup.createSubject(request); }

        @GetMapping("/teachers")
        @RequirePermission({"edu.students.view", "edu.setup.manage", "edu.results.view", "edu.marks.enter", "edu.exams.manage", "edu.fees.manage", "edu.fees.bill", "edu.duty.manage", "edu.boarding.manage", "edu.timetable.manage", "edu.attendance.take"})
        public List<AssignmentDto> teachers(@RequestParam int year) { return setup.listAssignments(year); }

        /** Subject teacher of a stream for a year (no subject = class teacher). Replaces the current one. */
        @PostMapping("/teachers")
        @RequirePermission("edu.setup.manage")
        public AssignmentDto assign(@Valid @RequestBody AssignTeacherRequest request) { return setup.assignTeacher(request); }

        @GetMapping("/grading-scales")
        @RequirePermission({"edu.students.view", "edu.setup.manage", "edu.results.view", "edu.marks.enter", "edu.exams.manage", "edu.fees.manage", "edu.fees.bill", "edu.duty.manage", "edu.boarding.manage", "edu.timetable.manage", "edu.attendance.take"})
        public List<ScaleDto> scales() { return setup.listScales(); }

        @PostMapping("/grading-scales")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edu.setup.manage")
        public ScaleDto createScale(@Valid @RequestBody CreateScaleRequest request) { return setup.createScale(request); }
    }

    @RestController
    @RequestMapping("/api/v1/edu/students")
    public static class Students {

        private final StudentService students;
        private final RowImport rowImport;

        public Students(StudentService students, RowImport rowImport) {
            this.students = students;
            this.rowImport = rowImport;
        }

        @GetMapping
        @RequirePermission({"edu.students.view", "edu.students.manage", "edu.fees.manage", "edu.fees.bill", "edu.boarding.manage"})
        public List<StudentDto> list(@RequestParam int year, @RequestParam(required = false) String stream) { return students.list(year, stream); }

        @GetMapping("/{admissionNo}")
        @RequirePermission({"edu.students.view", "edu.students.manage", "edu.fees.manage", "edu.fees.bill", "edu.boarding.manage"})
        public StudentDto get(@PathVariable String admissionNo) { return students.get(admissionNo); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edu.students.manage")
        public StudentDto admit(@Valid @RequestBody AdmitStudentRequest request) { return students.admit(request); }

        @PostMapping("/import")
        @RequirePermission("edu.students.manage")
        public RowImport.Result importRows(@Valid @RequestBody RowImport.Request<AdmitStudentRequest> request) { return rowImport.run(request, students::admit); }

        @PutMapping("/{admissionNo}")
        @RequirePermission("edu.students.manage")
        public StudentDto update(@PathVariable String admissionNo, @Valid @RequestBody UpdateStudentRequest request) { return students.update(admissionNo, request); }

        @PostMapping("/{admissionNo}/move")
        @RequirePermission("edu.students.manage")
        public StudentDto move(@PathVariable String admissionNo, @Valid @RequestBody MoveStudentRequest request) { return students.move(admissionNo, request); }

        @PostMapping("/{admissionNo}/leave")
        @RequirePermission("edu.students.manage")
        public StudentDto leave(@PathVariable String admissionNo, @Valid @RequestBody LeaveStudentRequest request) { return students.leave(admissionNo, request); }

        /** End of year: everyone moves up a grade (same stream name); the top grade graduates. Safe to rerun. */
        @PostMapping("/promote")
        @RequirePermission("edu.students.manage")
        public PromotionDto promote(@Valid @RequestBody PromoteRequest request) { return students.promote(request); }
    }

    @RestController
    @RequestMapping("/api/v1/edu/fees")
    public static class Fees {

        private final FeeService fees;
        private final FeeBillingService billing;

        public Fees(FeeService fees, FeeBillingService billing) {
            this.fees = fees;
            this.billing = billing;
        }

        @GetMapping("/structures")
        @RequirePermission({"edu.students.view", "edu.fees.manage", "edu.fees.bill"})
        public FeeStructureDto get(@RequestParam String term, @RequestParam String grade) { return fees.getStructure(term, grade); }

        @PutMapping("/structures")
        @RequirePermission("edu.fees.manage")
        public FeeStructureDto set(@Valid @RequestBody SetFeeStructureRequest request) { return fees.setStructure(request); }

        /** A fee slab: the same lines for grades X to Y in a term. */
        @PutMapping("/structures/slab")
        @RequirePermission("edu.fees.manage")
        public List<FeeStructureDto> setSlab(@Valid @RequestBody SetFeeSlabRequest request) { return fees.setSlab(request); }

        /** Starts a term's fees from another term's, optionally raised by a percentage. */
        @PostMapping("/structures/copy")
        @RequirePermission("edu.fees.manage")
        public List<FeeStructureDto> copy(@Valid @RequestBody CopyFeeStructuresRequest request) { return fees.copyStructures(request); }

        /** Bills each student what they owe for the term and were not yet charged (top-ups after the first run). Safe to rerun. */
        @PostMapping("/bill")
        @RequirePermission("edu.fees.bill")
        public BillingRunDto bill(@Valid @RequestBody BillFeesRequest request) { return billing.bill(request); }

        @GetMapping("/options")
        @RequirePermission({"edu.students.view", "edu.fees.manage", "edu.fees.bill"})
        public FeeOptionsDto options(@RequestParam String term, @RequestParam String student) { return fees.getOptions(term, student); }

        /** The student's optional items for the term (replaces the list). The next billing run charges the new ones. */
        @PutMapping("/options")
        @RequirePermission("edu.fees.manage")
        public FeeOptionsDto setOptions(@Valid @RequestBody SetFeeOptionsRequest request) { return fees.setOptions(request); }

        @GetMapping("/bursaries")
        @RequirePermission({"edu.students.view", "edu.fees.manage", "edu.fees.bill"})
        public List<BursaryDto> bursaries(@RequestParam String term) { return fees.listBursaries(term); }

        @PostMapping("/bursaries")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edu.fees.manage")
        public BursaryDto addBursary(@Valid @RequestBody AddBursaryRequest request) { return fees.addBursary(request); }

        @DeleteMapping("/bursaries/{term}/{student}/{name}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        @RequirePermission("edu.fees.manage")
        public void removeBursary(@PathVariable String term, @PathVariable String student, @PathVariable String name) { fees.removeBursary(term, student, name); }

        @GetMapping("/statement/{student}")
        @RequirePermission({"edu.students.view", "edu.fees.manage", "edu.fees.bill"})
        public FeeStatementDto statement(@PathVariable String student) { return fees.statement(student); }
    }

    @RestController
    @RequestMapping("/api/v1/edu/attendance")
    public static class Registers {

        private final RegisterService registers;

        public Registers(RegisterService registers) { this.registers = registers; }

        @PostMapping
        @RequirePermission("edu.attendance.take")
        public RegisterDto take(@Valid @RequestBody TakeRegisterRequest request) { return registers.take(request); }

        @GetMapping
        @RequirePermission({"edu.students.view", "edu.attendance.take"})
        public RegisterDto register(@RequestParam String stream, @RequestParam LocalDate date) { return registers.register(stream, date); }

        @GetMapping("/summary")
        @RequirePermission({"edu.students.view", "edu.attendance.take"})
        public List<AttendanceSummaryDto> summary(@RequestParam String term, @RequestParam(required = false) String stream, @RequestParam(required = false) String student) {
            return registers.summary(term, stream, student);
        }
    }

    @RestController
    @RequestMapping("/api/v1/edu")
    public static class Exams {

        private final ExamService exams;
        private final ResultService results;

        public Exams(ExamService exams, ResultService results) {
            this.exams = exams;
            this.results = results;
        }

        @GetMapping("/exams")
        @RequirePermission({"edu.results.view", "edu.exams.manage", "edu.marks.enter"})
        public List<ExamDto> list(@RequestParam int year) { return exams.listExams(year); }

        @PostMapping("/exams")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edu.exams.manage")
        public ExamDto create(@Valid @RequestBody CreateExamRequest request) { return exams.createExam(request); }

        @PostMapping("/exams/{code}/marks")
        @RequirePermission({"edu.marks.enter", "edu.exams.manage"})
        public MarksSavedDto marks(@PathVariable String code, @Valid @RequestBody EnterMarksRequest request) { return exams.enterMarks(code, request); }

        @PostMapping("/exams/{code}/publish")
        @RequirePermission("edu.exams.publish")
        public ExamDto publish(@PathVariable String code) { return exams.publish(code); }

        @PostMapping("/exams/{code}/reopen")
        @RequirePermission("edu.exams.publish")
        public ExamDto reopen(@PathVariable String code) { return exams.reopen(code); }

        @GetMapping("/combinations")
        @RequirePermission({"edu.results.view", "edu.exams.manage", "edu.marks.enter"})
        public List<CombinationDto> combinations(@RequestParam int year) { return exams.listCombinations(year); }

        @PostMapping("/combinations")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edu.exams.manage")
        public CombinationDto createCombination(@Valid @RequestBody CreateCombinationRequest request) { return exams.createCombination(request); }

        /** Merit list of a grade for an exam or combination code. */
        @GetMapping("/results")
        @RequirePermission({"edu.results.view", "edu.exams.manage"})
        public List<ResultRowDto> results(@RequestParam String source, @RequestParam String grade, @RequestParam(required = false) String stream) {
            return results.results(source, grade, stream);
        }

        @GetMapping("/results/slip")
        @RequirePermission({"edu.results.view", "edu.exams.manage"})
        public ResultSlipDto slip(@RequestParam String source, @RequestParam String admissionNo) { return results.slip(source, admissionNo); }
    }

    @RestController
    @RequestMapping("/api/v1/edu/duty-rosters")
    public static class DutyRosters {

        private final DutyService duty;

        public DutyRosters(DutyService duty) { this.duty = duty; }

        /** Creates the roster and fills it: N teachers per school day or week, fewest duties first, skipping teachers away. */
        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edu.duty.manage")
        public DutyRosterDto create(@Valid @RequestBody CreateDutyRosterRequest request) { return duty.createRoster(request); }

        @GetMapping("/{code}")
        @RequirePermission({"edu.students.view", "edu.duty.manage"})
        public DutyRosterDto get(@PathVariable String code) { return duty.getRoster(code); }

        @PostMapping("/{code}/regenerate")
        @RequirePermission("edu.duty.manage")
        public DutyRosterDto regenerate(@PathVariable String code, @Valid @RequestBody RegenerateRosterRequest request) { return duty.regenerate(code, request); }

        @PostMapping("/{code}/swap")
        @RequirePermission("edu.duty.manage")
        public DutyRosterDto swap(@PathVariable String code, @Valid @RequestBody SwapDutyRequest request) { return duty.swap(code, request); }

        @GetMapping("/on-duty")
        @RequirePermission({"edu.students.view", "edu.duty.manage"})
        public List<OnDutyDto> onDuty(@RequestParam LocalDate date) { return duty.onDuty(date); }
    }

    @RestController
    @RequestMapping("/api/v1/edu/boarding")
    public static class Boarding {

        private final BoardingService boarding;

        public Boarding(BoardingService boarding) { this.boarding = boarding; }

        @GetMapping("/dormitories")
        @RequirePermission({"edu.students.view", "edu.boarding.manage"})
        public List<DormitoryDto> dormitories() { return boarding.listDormitories(); }

        @PostMapping("/dormitories")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edu.boarding.manage")
        public DormitoryDto createDormitory(@Valid @RequestBody CreateDormitoryRequest request) { return boarding.createDormitory(request); }

        @PutMapping("/dormitories/{code}")
        @RequirePermission("edu.boarding.manage")
        public DormitoryDto changeDormitory(@PathVariable String code, @Valid @RequestBody ChangeDormitoryRequest request) { return boarding.changeDormitory(code, request); }

        @GetMapping("/boarders")
        @RequirePermission({"edu.students.view", "edu.boarding.manage"})
        public List<BoarderDto> boarders(@RequestParam String term, @RequestParam(required = false) String dormitory) { return boarding.listBoarders(term, dormitory); }

        @GetMapping("/occupancy")
        @RequirePermission({"edu.students.view", "edu.boarding.manage"})
        public List<OccupancyDto> occupancy(@RequestParam String term) { return boarding.occupancy(term); }

        @PostMapping("/allocations")
        @RequirePermission("edu.boarding.manage")
        public BoarderDto allocate(@Valid @RequestBody AllocateBedRequest request) { return boarding.allocate(request); }

        /** Removes the student's bed for the term (day scholar). Billed fees are not changed. */
        @DeleteMapping("/allocations/{term}/{admissionNo}")
        @RequirePermission("edu.boarding.manage")
        public boolean remove(@PathVariable String term, @PathVariable String admissionNo) { return boarding.makeDayScholar(admissionNo, term); }

        @PostMapping("/roll-over")
        @RequirePermission("edu.boarding.manage")
        public RollOverDto rollOver(@Valid @RequestBody RollOverRequest request) { return boarding.rollOver(request); }

        @GetMapping("/exeats")
        @RequirePermission({"edu.students.view", "edu.boarding.manage"})
        public List<ExeatDto> outNow() { return boarding.outNow(); }

        @PostMapping("/exeats")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edu.boarding.manage")
        public ExeatDto sendOut(@Valid @RequestBody CreateExeatRequest request) { return boarding.sendOut(request); }

        @PostMapping("/exeats/{id}/return")
        @RequirePermission("edu.boarding.manage")
        public ExeatDto returnOne(@PathVariable UUID id) { return boarding.cameBack(id); }
    }

    @RestController
    @RequestMapping("/api/v1/edu/timetables")
    public static class Timetables {

        private final TimetableService timetables;

        public Timetables(TimetableService timetables) { this.timetables = timetables; }

        /** Settings, lessons per week per stream and subject, teacher unavailability; generated at once unless autoGenerate is false (build by hand). */
        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edu.timetable.manage")
        public TimetableDto create(@Valid @RequestBody CreateTimetableRequest request) { return timetables.create(request); }

        /** The whole week, or filtered by stream, grade, subject department, teacher or one slot. Drafts only for timetable managers. */
        @GetMapping("/{code}")
        @RequirePermission({"edu.students.view", "edu.timetable.manage"})
        public TimetableDto get(@PathVariable String code, @RequestParam(required = false) String stream, @RequestParam(required = false) String grade,
            @RequestParam(required = false) String department, @RequestParam(required = false) String teacher, @RequestParam(required = false) Integer day,
            @RequestParam(required = false) Integer period) { return timetables.get(code, new TimetableService.Filter(stream, grade, department, teacher, day, period)); }

        /** The signed-in teacher's own week; with a date, also the cover they take and the cover for their lessons. */
        @GetMapping("/{code}/mine")
        public MyTimetableDto mine(@PathVariable String code, @RequestParam(required = false) LocalDate date) { return timetables.mine(code, date); }

        @PostMapping("/{code}/generate")
        @RequirePermission("edu.timetable.manage")
        public TimetableDto generate(@PathVariable String code, @Valid @RequestBody GenerateTimetableRequest request) { return timetables.generate(code, request); }

        @PostMapping("/{code}/lessons")
        @RequirePermission("edu.timetable.manage")
        public TimetableDto addLesson(@PathVariable String code, @Valid @RequestBody AddLessonRequest request) { return timetables.addLesson(code, request); }

        @DeleteMapping("/{code}/lessons/{stream}/{day}/{period}")
        @RequirePermission("edu.timetable.manage")
        public TimetableDto removeLesson(@PathVariable String code, @PathVariable String stream, @PathVariable int day, @PathVariable int period) {
            return timetables.removeLesson(code, stream, day, period);
        }

        @PostMapping("/{code}/move")
        @RequirePermission("edu.timetable.manage")
        public TimetableDto move(@PathVariable String code, @Valid @RequestBody MoveLessonRequest request) { return timetables.move(code, request); }

        @PostMapping("/{code}/publish")
        @RequirePermission("edu.timetable.manage")
        public TimetableDto publish(@PathVariable String code) { return timetables.publish(code); }

        /** Teacher away From..To: each of their lessons gets a free teacher (same subject first, fewest covers). */
        @PostMapping("/{code}/cover")
        @RequirePermission("edu.timetable.manage")
        public List<CoverDto> cover(@PathVariable String code, @Valid @RequestBody CoverRequest request) { return timetables.planCover(code, request); }

        @GetMapping("/{code}/cover")
        @RequirePermission({"edu.students.view", "edu.timetable.manage"})
        public List<CoverDto> covers(@PathVariable String code, @RequestParam LocalDate date) { return timetables.covers(code, date); }
    }

    @RestController
    @RequestMapping("/api/v1/edu")
    public static class SchoolDesk {

        private final SchoolSetupService setup;
        private final FeeService fees;
        private final ExamService exams;
        private final DutyService duty;
        private final TimetableService timetables;

        public SchoolDesk(SchoolSetupService setup, FeeService fees, ExamService exams, DutyService duty, TimetableService timetables) {
            this.setup = setup;
            this.fees = fees;
            this.exams = exams;
            this.duty = duty;
            this.timetables = timetables;
        }

        /** Empty lists for what the user may not set up. */
        @GetMapping("/choices")
        @RequirePermission({"edu.students.view", "edu.setup.manage", "edu.results.view", "edu.marks.enter", "edu.exams.manage", "edu.fees.manage", "edu.fees.bill", "edu.duty.manage", "edu.boarding.manage", "edu.timetable.manage", "edu.attendance.take"})
        public SchoolChoicesDto choices() { return setup.choices(); }

        @PutMapping("/terms/{code}")
        @RequirePermission("edu.setup.manage")
        public TermDto changeTerm(@PathVariable String code, @Valid @RequestBody ChangeTermRequest request) { return setup.changeTerm(code, request); }

        @PutMapping("/grades/{code}")
        @RequirePermission("edu.setup.manage")
        public GradeDto changeGrade(@PathVariable String code, @Valid @RequestBody ChangeGradeRequest request) { return setup.changeGrade(code, request); }

        @PutMapping("/streams/{code}")
        @RequirePermission("edu.setup.manage")
        public StreamDto changeStream(@PathVariable String code, @Valid @RequestBody ChangeStreamRequest request) { return setup.changeStream(code, request); }

        @PutMapping("/subjects/{code}")
        @RequirePermission("edu.setup.manage")
        public SubjectDto changeSubject(@PathVariable String code, @Valid @RequestBody ChangeSubjectRequest request) { return setup.changeSubject(code, request); }

        /** Every grade's fees in a term. */
        @GetMapping("/fees/structures/list")
        @RequirePermission({"edu.students.view", "edu.fees.manage", "edu.fees.bill"})
        public List<FeeStructureDto> feeStructures(@RequestParam String term) { return fees.structures(term); }

        @GetMapping("/fees/billed")
        @RequirePermission({"edu.students.view", "edu.fees.manage", "edu.fees.bill"})
        public List<BilledStudentDto> billed(@RequestParam String term) { return fees.billed(term); }

        @GetMapping("/exams/{code}")
        @RequirePermission({"edu.results.view", "edu.exams.manage", "edu.marks.enter"})
        public ExamDetailDto exam(@PathVariable String code) { return exams.detail(code); }

        @PutMapping("/exams/{code}")
        @RequirePermission("edu.exams.manage")
        public ExamDto changeExam(@PathVariable String code, @Valid @RequestBody ChangeExamRequest request) { return exams.changeExam(code, request); }

        @DeleteMapping("/exams/{code}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        @RequirePermission("edu.exams.manage")
        public void removeExam(@PathVariable String code) { exams.removeExam(code); }

        /** For the subject's teacher (or an exam manager): the stream's students and their marks so far. */
        @GetMapping("/exams/{code}/marks")
        @RequirePermission({"edu.marks.enter", "edu.exams.manage"})
        public MarkSheetDto markSheet(@PathVariable String code, @RequestParam String stream, @RequestParam String subject) { return exams.markSheet(code, stream, subject); }

        @DeleteMapping("/combinations/{code}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        @RequirePermission("edu.exams.manage")
        public void removeCombination(@PathVariable String code) { exams.removeCombination(code); }

        @GetMapping("/duty-rosters")
        @RequirePermission({"edu.students.view", "edu.duty.manage"})
        public List<DutyRosterSummaryDto> rosters() { return duty.rosters(); }

        @DeleteMapping("/duty-rosters/{code}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        @RequirePermission("edu.duty.manage")
        public void removeRoster(@PathVariable String code) { duty.removeRoster(code); }

        /** Drafts only for those who make timetables. */
        @GetMapping("/timetables")
        @RequirePermission({"edu.students.view", "edu.timetable.manage"})
        public List<TimetableSummaryDto> timetables() { return timetables.list(); }

        @DeleteMapping("/timetables/{code}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        @RequirePermission("edu.timetable.manage")
        public void removeTimetable(@PathVariable String code) { timetables.remove(code); }
    }
}
