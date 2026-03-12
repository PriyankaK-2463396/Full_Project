using System.Collections.Generic;
using System.Threading.Tasks;
using cts_quiz_backend.DTOs.Publish;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface IPublishService
    {
        Task<PublishResponseDto> PublishAsync(CreatePublishDto createPublishDto);
        Task<IEnumerable<PublishResponseDto>> GetAllPublishedAsync();
        Task<bool> UnpublishAsync(int id);
    }
}