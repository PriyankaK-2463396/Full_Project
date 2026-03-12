using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.DTOs.Publish;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Areas.Host.Controllers
{
    [Area("Host")]
    [Route("api/[area]/[controller]")]
    [ApiController]
    public class PublishController : ControllerBase
    {
        private readonly IPublishService _publishService;

        public PublishController(IPublishService publishService)
        {
            _publishService = publishService;
        }

        /// <summary>
        /// Publish a quiz or question
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<PublishResponseDto>> Publish(CreatePublishDto createPublishDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var published = await _publishService.PublishAsync(createPublishDto);
            return Ok(published);
        }

        /// <summary>
        /// Get all published items
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<PublishResponseDto>>> GetAllPublished()
        {
            var published = await _publishService.GetAllPublishedAsync();
            return Ok(published);
        }

        /// <summary>
        /// Unpublish an item
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> Unpublish(int id)
        {
            var result = await _publishService.UnpublishAsync(id);
            if (!result)
                return NotFound(new { message = "Published item not found" });

            return NoContent();
        }
    }
}