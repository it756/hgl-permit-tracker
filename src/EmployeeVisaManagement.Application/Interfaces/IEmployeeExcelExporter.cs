using EmployeeVisaManagement.Application.DTOs;

namespace EmployeeVisaManagement.Application.Interfaces;

public interface IEmployeeExcelExporter
{
    byte[] CreateWorkbook(IReadOnlyCollection<EmployeeDto> employees);
}
