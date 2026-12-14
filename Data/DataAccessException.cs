#nullable enable
using System;

namespace FestivalOps.Data
{

	/// The only exception type the Data layer lets escape. The repository catches
	/// the MySQL driver's own exceptions and re-throws them as this type, so the
	/// layers above never need to know which database driver is in use.
	/// </summary>
	public class DataAccessException : Exception
	{
		/// True when the failure was a duplicate e-mail address (MySQL error 1062).</summary>
		public bool IsDuplicateEmail { get; }

		public DataAccessException(string message, Exception? inner = null, bool isDuplicateEmail = false)
			: base(message, inner)
		{
			IsDuplicateEmail = isDuplicateEmail;
		}
	}
}
