namespace NatoHrmsBackend.Models
{
	public class CertificationInput
	{
		public string Name { get; set; } = "";
		public string? Link { get; set; }
		public string ExpiryDate { get; set; } = ""; // DD/MM/YYYY on multipart forms
	}

	public class EmployeeCertification
	{
		public int CertificationId { get; set; }
		public int SubmissionId { get; set; }
		public string Name { get; set; } = "";
		public string? Link { get; set; }
		public DateTime ExpiryDate { get; set; }
		public int DaysRemaining { get; set; }
		public string Status { get; set; } = "";
	}

	public class EmployeeExpiryRow
	{
		public int SubmissionId { get; set; }
		public string FirstName { get; set; } = "";
		public string LastName { get; set; } = "";
		public string? PassportNo { get; set; }
		public DateTime? PassportExpiryDate { get; set; }
		public int? CertificationId { get; set; }
		public string? CertificationName { get; set; }
		public string? CertificationLink { get; set; }
		public DateTime? CertificationExpiryDate { get; set; }
		public int DaysRemaining { get; set; }
		public string ItemType { get; set; } = "";
	}
}
