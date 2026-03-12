using System;
using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class QuizSession
{
    public int SessionId { get; set; }

    public int? QuizId { get; set; }
    
    public int? SurveyId { get; set; }
    
    public int? PollId { get; set; }

    public string? HostId { get; set; }

    public string? SessionCode { get; set; }

    public DateTime? StartedAt { get; set; }

    public DateTime? EndedAt { get; set; }

    public string? Status { get; set; }

    public bool ShowLeaderboardAfterQuestion { get; set; } = false;

    public bool ShowLeaderboardAtEndOnly { get; set; } = false;

    public bool LeaderboardVisible { get; set; } = false;
    
    public int? CurrentQuestionId { get; set; }
    
    public bool AutoModeEnabled { get; set; } = true; // Default to auto mode
    
    public DateTime? CurrentQuestionStartTime { get; set; }
    
    public int? TimerDurationSeconds { get; set; }

    public virtual Quize? Quiz { get; set; }

    public virtual ICollection<Participant> Participants { get; set; } = new List<Participant>();

    public virtual ICollection<Publish> Publishes { get; set; } = new List<Publish>();

    public virtual ICollection<SessionQuestion> SessionQuestions { get; set; } = new List<SessionQuestion>();

    public virtual ICollection<Poll> Polls { get; set; } = new List<Poll>();
}
