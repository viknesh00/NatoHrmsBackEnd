namespace NatoHrmsBackend.Models
{
	public class EmployeeDetailList
	{
		public int SubmissionId { get; set; }
		public string FirstName { get; set; }
		public string LastName { get; set; }
		public DateTime DateOfBirth { get; set; }
		public string PlaceOfBirth { get; set; }
		public string MobileNumber { get; set; }
		public string PassportNo { get; set; }
		public DateTime? PassportIssueDate { get; set; }
		public DateTime? PassportExpiryDate { get; set; }
		public string? PassportStatus { get; set; }
		public string? MaskedPassportNo { get; set; }
		public int? PassportDaysRemaining { get; set; }
		public string? PassportDocumentFileName { get; set; }
		public string? SALCode { get; set; }
		public string City { get; set; }
		public string Country { get; set; }
		public string CurrentAddress { get; set; }
		public string? NConsEmail { get; set; }
		public string? NConsEmailStatus { get; set; }
		public string PersonalEmail { get; set; }
		public int CertificateCount { get; set; }
		public string? EmployeeStatus { get; set; }   // Active / Inactive
		public string? WorkStatus { get; set; }       // latest work status record (Active / Deactive)
		public string? WorkPmName { get; set; }
		public DateTime? WorkStartDate { get; set; }
		public DateTime? WorkEndDate { get; set; }
		public string? WorkAsset { get; set; }
		public string? WorkComments { get; set; }
		public string? WorkActivity { get; set; }
		public bool? ConsentGiven { get; set; }
		public DateTime? ConsentAt { get; set; }
		public string? VisaType { get; set; }
		public DateTime? WorkVisaExpiryDate { get; set; }
		public string? HasSiemensIdCard { get; set; }
		public DateTime? SiemensIdReceivedMonth { get; set; }
		public string? SiemensGid { get; set; }
		public string? WhatsAppNumber { get; set; }
		public DateTime SubmittedAt { get; set; }
		public DateTime? UpdatedAt { get; set; }
		public string? UpdatedBy { get; set; }
		public string? PassportCopyFileName { get; set; }
		public string? PassportCopyContentType { get; set; }
		public string? PassportPhotoFileName { get; set; }
		public string? PassportPhotoContentType { get; set; }
	}
}
