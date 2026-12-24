namespace NatoHrmsBackend.Models
{
	public class EmployeePassportDetails
	{
		public int SubmissionId { get; set; }
		public DateTime? PassportIssueDate { get; set; }
		public DateTime? PassportExpiryDate { get; set; }
		public string? PassportDocumentFileName { get; set; }
		public string? MaskedPassportNo { get; set; }
		public int? PassportDaysRemaining { get; set; }
		public string? PassportStatus { get; set; }
		public string? PassportNo { get; set; }
		public string? SiemensGid { get; set; }
	}
}
