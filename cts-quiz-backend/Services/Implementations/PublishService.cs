using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using cts_quiz_backend.Data;
using cts_quiz_backend.Models;
using cts_quiz_backend.DTOs.Publish;
using cts_quiz_backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace cts_quiz_backend.Services.Implementations
{
    public class PublishService : IPublishService
    {
        private readonly QuizDbContext _context;

        public PublishService(QuizDbContext context)
        {
            _context = context;
        }

        public async Task<PublishResponseDto> PublishAsync(CreatePublishDto createPublishDto)
        {
            var publish = new Publish
            {
                QuizId = createPublishDto.QuizId,
                QuestionId = createPublishDto.QuestionId,
                HostId = createPublishDto.PublishedBy,
                TimeStamp = DateTime.UtcNow,
                Status = "Published"
            };

            _context.Publishes.Add(publish);
            await _context.SaveChangesAsync();

            return MapToResponseDto(publish);
        }

        public async Task<IEnumerable<PublishResponseDto>> GetAllPublishedAsync()
        {
            var published = await _context.Publishes
                .Include(p => p.Quiz)
                .ToListAsync();
            return published.Select(MapToResponseDto);
        }

        public async Task<bool> UnpublishAsync(int id)
        {
            var publish = await _context.Publishes.FindAsync(id);
            if (publish == null) return false;

            _context.Publishes.Remove(publish);
            await _context.SaveChangesAsync();

            return true;
        }

        private PublishResponseDto MapToResponseDto(Publish publish)
        {
            return new PublishResponseDto
            {
                PublishId = publish.PublishId,
                QuizId = publish.QuizId,
                QuestionId = publish.QuestionId,
                PublishedBy = publish.HostId,
                PublishedAt = publish.TimeStamp,
                QuizName = publish.Quiz?.QuizName,
                QuizNumber = publish.Quiz?.QuizNumber,
                Category = "General" // Default category since Quize model doesn't have Category property
            };
        }
    }
}