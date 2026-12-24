using Microsoft.EntityFrameworkCore;
using NatoHrmsBackend.Models;

namespace NatoHrmsBackend.Data
{
	public class ApplicationDbContext : DbContext
	{
		public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
			: base(options) { }

		public DbSet<User> Users { get; set; }
		public DbSet<UserLogin> UserLogins { get; set; }
		public DbSet<UserList> UserLists { get; set; }
		public DbSet<SalaryDetail> SalaryDetails { get; set; }
		public DbSet<Announcement> Announcements { get; set; }
		public DbSet<AnnouncementList>AnnouncementLists { get; set; }
		public DbSet<UserLeaveRequest>UserLeaveRequests { get; set; }
		public DbSet<Attendance> Attendance { get; set; }
		public DbSet<AttendanceResponse> AttendanceResponses { get; set; }
		public DbSet<AttendanceRequest> AttendanceRequests { get; set; }
		public DbSet<AttendanceMonthlyResponse> AttendanceMonthlyResponses { get; set; }
		public DbSet<AttendanceMonthlyRequest> AttendanceMonthlyRequests { get; set; }
		public DbSet<DepartmentTiming> DepartmentTimings { get; set; }
		public DbSet<DepartmentTimingResponse> DepartmentTimingResponses { get; set; }
		public DbSet<TimeSheetResponse>TimeSheetResponses { get; set; }
		public DbSet<EmailCheckResponses>EmailCheckResponses { get; set; }
		public DbSet<DropDownItem> DropDownItems { get; set; }
		public DbSet<HolidayResponse> HolidayResponses { get; set; }
		public DbSet<CompanyDocument> CompanyDocuments { get; set; }
		public DbSet<CompanyDocumentDownload> CompanyDocumentDownloads { get; set; }
		public DbSet<JobResponse> JobResponses { get; set; }
		public DbSet<Job> Jobs { get; set; }
		public DbSet<JobApplication> JobApplications { get; set; }
		public DbSet<ProjectResponse> ProjectResponses { get; set; }
		public DbSet<AssignedEmployeeResponse> AssignedEmployeeResponses { get; set; }
		public DbSet<AssignProjectResponse> AssignProjectResponses { get; set; }
		public DbSet<EmployeeDetailSubmission> EmployeeDetailSubmissions { get; set; }
		public DbSet<EmployeeDetailList> EmployeeDetailLists { get; set; }
		public DbSet<EmployeeDetailFile> EmployeeDetailFileResults { get; set; }
		public DbSet<EmployeeCertificate> EmployeeCertificateResults { get; set; }
		public DbSet<EmployeeCertification> EmployeeCertifications { get; set; }
		public DbSet<EmployeeExpiryRow> EmployeeExpiryRows { get; set; }
		public DbSet<EmployeePassportDetails> EmployeePassportDetailsRows { get; set; }
		public DbSet<EmployeePassportDocument> EmployeePassportDocuments { get; set; }
		public DbSet<WorkStatusRow> WorkStatusRows { get; set; }
		public DbSet<HiddenColumnRow> HiddenColumnRows { get; set; }
		public DbSet<ActivityRow> ActivityRows { get; set; }
		public DbSet<AssetRow> AssetRows { get; set; }

		protected override void OnModelCreating(ModelBuilder modelBuilder)
		{
			base.OnModelCreating(modelBuilder);
			modelBuilder.Entity<UserList>().HasNoKey();
			modelBuilder.Entity<SalaryDetail>().HasNoKey();
			modelBuilder.Entity<Announcement>().HasNoKey();
			modelBuilder.Entity<AnnouncementList>().HasNoKey();
			modelBuilder.Entity<UserLeaveRequest>().HasNoKey();
			modelBuilder.Entity<Attendance>().HasNoKey();
			modelBuilder.Entity<AttendanceResponse>().HasNoKey();
			modelBuilder.Entity<AttendanceRequest>().HasNoKey();
			modelBuilder.Entity<AttendanceMonthlyResponse>().HasNoKey();
			modelBuilder.Entity<AttendanceMonthlyRequest>().HasNoKey();
			modelBuilder.Entity<DepartmentTiming>().HasNoKey();
			modelBuilder.Entity<DepartmentTimingResponse>().HasNoKey();
			modelBuilder.Entity<TimeSheetResponse>().HasNoKey();
			modelBuilder.Entity<EmailCheckResponses>().HasNoKey();
			modelBuilder.Entity<DropDownItem>().HasNoKey();
			modelBuilder.Entity<HolidayResponse>().HasNoKey();
			modelBuilder.Entity<CompanyDocument>().HasNoKey();
			modelBuilder.Entity<CompanyDocumentList>().HasNoKey();
			modelBuilder.Entity<CompanyDocumentDownload>().HasNoKey();
			modelBuilder.Entity<Job>().HasNoKey();
			modelBuilder.Entity<JobApplication>().HasNoKey();
			modelBuilder.Entity<ProjectResponse>().HasNoKey();
			modelBuilder.Entity<AssignedEmployeeResponse>().HasNoKey();
			modelBuilder.Entity<AssignProjectResponse>().HasNoKey();
			modelBuilder.Entity<EmployeeDetailSubmission>().HasNoKey();
			modelBuilder.Entity<EmployeeDetailList>().HasNoKey();
			modelBuilder.Entity<EmployeeDetailList>().Ignore(e => e.PassportIssueDate);
			modelBuilder.Entity<EmployeeDetailList>().Ignore(e => e.PassportExpiryDate);
			modelBuilder.Entity<EmployeeDetailList>().Ignore(e => e.PassportStatus);
			modelBuilder.Entity<EmployeeDetailList>().Ignore(e => e.MaskedPassportNo);
			modelBuilder.Entity<EmployeeDetailList>().Ignore(e => e.PassportDaysRemaining);
			modelBuilder.Entity<EmployeeDetailList>().Ignore(e => e.PassportDocumentFileName);
			modelBuilder.Entity<EmployeeDetailList>().Ignore(e => e.SiemensGid);
			modelBuilder.Entity<EmployeeDetailFile>().HasNoKey();
			modelBuilder.Entity<EmployeeCertificate>().HasNoKey();
			modelBuilder.Entity<EmployeeCertification>().HasNoKey();
			modelBuilder.Entity<EmployeeExpiryRow>().HasNoKey();
			modelBuilder.Entity<EmployeePassportDetails>().HasNoKey();
			modelBuilder.Entity<EmployeePassportDocument>().HasNoKey();
			modelBuilder.Entity<WorkStatusRow>().HasNoKey();
			modelBuilder.Entity<HiddenColumnRow>().HasNoKey();
			modelBuilder.Entity<ActivityRow>().HasNoKey();
			modelBuilder.Entity<AssetRow>().HasNoKey();



			modelBuilder.Entity<User>()
				.HasKey(u => u.UserId);

			modelBuilder.Entity<UserLogin>()
				.HasOne(ul => ul.User)
				.WithMany()
				.HasForeignKey(ul => ul.UserId)
				.OnDelete(DeleteBehavior.Cascade);

			modelBuilder.Entity<JobResponse>().HasKey(j => j.JobId);
		}
	}
}
