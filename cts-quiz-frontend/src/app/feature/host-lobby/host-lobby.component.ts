import { Component, OnInit, OnDestroy, signal, computed, inject, effect } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { MatSnackBar } from '@angular/material/snack-bar';
import { HttpClient } from '@angular/common/http';
import * as signalR from '@microsoft/signalr';
import { environment } from '../../../environments/environment';
import { LeaderboardService } from '../../services/leaderboard.service';
import { QuizPublishService } from '../../services/quiz-publish.service';
import { LeaderboardTopnComponent } from '../leaderboard-topn/leaderboard-topn.component';
import { LeaderboardPodiumComponent } from '../leaderboard-podium/leaderboard-podium.component';
import { LeaderboardProgressiveComponent } from '../leaderboard-progressive/leaderboard-progressive.component';
import { LeaderboardCategoryComponent } from '../leaderboard-category/leaderboard-category.component';
import { OptionBargraphComponent } from '../option-bargraph/option-bargraph.component';
import { PollService } from '../../services/poll.service';
import { AuthService } from '../../services/auth.service';
import { SurveyService } from '../../services/survey.service';

interface ParticipantProgress {
  totalParticipants: number;
  submittedCount: number;
  percentage: number;
}

interface QuestionTimer {
  questionId: number;
  remainingSeconds: number;
  totalSeconds: number;
}

interface SessionData {
  sessionId: number;
  sessionCode: string;
  quizName: string;
  startedAt?: string;
  endedAt?: string;
  status: string;
  totalQuestions: number;
}

interface QuestionData {
  questionId: number;
  questionText: string;
  timerSeconds: number;
  questionNumber: number;
}

interface ParticipantDetail {
  participantId: number;
  nickname: string;
  totalScore: number;
  hasSubmittedCurrentQuestion: boolean;
  totalAnswered: number;
  correctAnswers: number;
  joinedAt?: string;
}

@Component({
  selector: 'app-host-lobby',
  templateUrl: './host-lobby.component.html',
  styleUrls: ['./host-lobby.component.css'],
  standalone: true,
  imports: [CommonModule, FormsModule,
            LeaderboardTopnComponent, LeaderboardPodiumComponent, LeaderboardProgressiveComponent,
            LeaderboardCategoryComponent, OptionBargraphComponent]
})
export class HostLobbyComponent implements OnInit, OnDestroy {
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private snackBar = inject(MatSnackBar);
  private http = inject(HttpClient);
  private leaderboardService = inject(LeaderboardService);
  private quizPublishService = inject(QuizPublishService);
  private pollService = inject(PollService);
    private authService = inject(AuthService);
  private surveyService = inject(SurveyService);
  
  // SignalR Hub Connection
  private hubConnection?: signalR.HubConnection;
  
  // Component state
  sessionCode = signal<string>('');
  quizId = signal<number>(0);
  sessionId = signal<number>(0);
  pollId = signal<number>(0);
  surveyId = signal<number>(0);
  sessionType = signal<'quiz' | 'poll' | 'survey'>('quiz');
  mode = signal<'manual' | 'auto'>('auto'); // Start in auto mode
  connectionStatus = signal<'connecting' | 'connected' | 'disconnected'>('connecting');
  hostJustJoined = signal<boolean>(false); // Track if host just joined mid-session
  
  // Session and quiz state
  sessionData = signal<SessionData | null>(null);
  currentQuestion = signal<QuestionData | null>(null);
  allQuestions = signal<QuestionData[]>([]);
  quizStarted = signal<boolean>(false);
  waitingForStart = signal<boolean>(true);
  countdown = signal<number>(0);
  private countdownInterval: any;
  private questionTimerInterval: any;
  private participantRefreshInterval: any; // ✅ Bug #3: Periodic participant sync
  private isProcessingTimerExpiry: boolean = false; // Prevent re-entry
  private processedTimerExpiries = new Set<number>(); // Track which questions have had timer expiry handled
  
  // Live quiz state
  currentQuestionId = signal<number>(1);
  participantProgress = signal<ParticipantProgress>({
    totalParticipants: 0,
    submittedCount: 0,
    percentage: 0
  });
  questionTimer = signal<QuestionTimer>({
    questionId: 1,
    remainingSeconds: 0,
    totalSeconds: 0
  });
  
  leaderboardVisible = signal<boolean>(false);
  showLeaderboardAfterQuestion = signal<boolean>(false);
  showLeaderboardAtEndOnly = signal<boolean>(false);
  quizEnded = signal<boolean>(false);
  // jumpToQuestion: number = 1; // REMOVED: Force navigation causes duplicate submissions
  
  // NEW: Interactive-Style Leaderboard Modes
  showTopNLeaderboard = signal<boolean>(false);
  showPodiumLeaderboard = signal<boolean>(false);
  showProgressiveLeaderboard = signal<boolean>(false);
  showCategoryLeaderboard = signal<boolean>(false);
  showOptionBarGraph = signal<boolean>(true); // Option bar graph (default enabled)
  selectedLeaderboardMode = signal<'dynamic' | 'podium' | 'progressive' | 'category' | null>(null);
  
  // Leaderboard overlay for host view
  showLeaderboardOverlay = signal<boolean>(false);
  leaderboardData = signal<any>(null);
  isLoadingLeaderboard = signal<boolean>(false);
  leaderboardDisplayDuration = signal<number>(5); // Default 5 seconds
  
  // NEW: Interactive-Style Overlays
  showInteractiveOverlay = signal<boolean>(false);
  interactiveOverlayType = signal<'topn' | 'podium' | 'progressive' | 'category' | 'option-bar' | null>(null);
  interactiveOverlayData = signal<any>(null);
  
  // Participant list with live status
  participantList = signal<ParticipantDetail[]>([]);
  
  // Prevent multiple end quiz calls
  private isEndingQuiz = false;
  
  // Computed properties
  progressPercentage = computed(() => this.participantProgress().percentage);
  timerProgress = computed(() => {
    const timer = this.questionTimer();
    if (timer.totalSeconds === 0) return 0;
    return (timer.remainingSeconds / timer.totalSeconds) * 100;
  });
  timerDisplay = computed(() => {
    const seconds = this.questionTimer().remainingSeconds;
    const mins = Math.floor(seconds / 60);
    const secs = seconds % 60;
    return `${mins.toString().padStart(2, '0')}:${secs.toString().padStart(2, '0')}`;
  });
  countdownDisplay = computed(() => {
    const seconds = this.countdown();
    const mins = Math.floor(seconds / 60);
    const secs = seconds % 60;
    return `${mins.toString().padStart(2, '0')}:${secs.toString().padStart(2, '0')}`;
  });
  currentQuestionText = computed(() => this.currentQuestion()?.questionText || 'Loading...');
  currentQuestionNumber = computed(() => this.currentQuestion()?.questionNumber || 1);
  totalQuestions = computed(() => this.allQuestions().length);

  constructor() {
    // Watch for timer expiration and handle leaderboard/question advancement
    effect(() => {
      const timer = this.questionTimer();
      const isStarted = this.quizStarted();
      const isEnded = this.quizEnded();
      
      // Only process if quiz is active and timer has expired (0 or below)
      if (isStarted && !isEnded && timer.remainingSeconds <= 0 && timer.totalSeconds > 0) {
        // Check if this question's timer expiry was already processed
        if (this.processedTimerExpiries.has(timer.questionId)) {
          console.log('[HostLobby] Timer expiry already processed for question:', timer.questionId, '- skipping');
          return;
        }
        
        // Prevent multiple triggers
        if (!this.isProcessingTimerExpiry) {
          this.isProcessingTimerExpiry = true;
          console.log('[HostLobby] Timer expired for question:', timer.questionId, 'remaining:', timer.remainingSeconds);
          
          // Mark this question as processed
          this.processedTimerExpiries.add(timer.questionId);
          
          // Use setTimeout to break out of the effect context
          setTimeout(() => {
            this.handleTimerExpiry().finally(() => {
              this.isProcessingTimerExpiry = false;
            });
          }, 0);
        }
      }
    });
  }

  ngOnInit() {
    console.log('[HostLobby] Component initialized');
    // Get query parameters
    this.route.queryParams.subscribe(async params => {
      const code = params['sessionCode'] || '';
      const id = +params['quizId'] || 0;
      const pollIdParam = +params['pollId'] || 0;
      const surveyIdParam = +params['surveyId'] || 0;
      const mode = params['mode'] === 'auto' ? 'auto' : 'manual';
      const type = params['sessionType'] || 'quiz';
      
      console.log('[HostLobby] Params:', { sessionCode: code, quizId: id, pollId: pollIdParam, surveyId: surveyIdParam, mode, sessionType: type });
      
      this.sessionCode.set(code);
      this.quizId.set(id);
      this.pollId.set(pollIdParam);
      this.surveyId.set(surveyIdParam);
      this.mode.set(mode);
      this.sessionType.set(type as 'quiz' | 'poll' | 'survey');
      
      if (this.sessionCode()) {
        console.log('[HostLobby] Loading session data...');
        await this.loadSessionData();
        console.log('[HostLobby] Session loaded, initializing SignalR...');
        await this.initializeSignalR();
        console.log('[HostLobby] Initialization complete');
        console.log('[HostLobby] Final state - waiting:', this.waitingForStart(), 'started:', this.quizStarted(), 'countdown:', this.countdown());
        
        // Start periodic session status check (every 3 seconds)
        this.startSessionStatusPolling();
      } else {
       this.snackBar.open('⚠️ No session code provided', 'Close', { duration: 4000 });
        this.router.navigate(['/host/manage-content']);
      }
    });
  }

  ngOnDestroy() {
    this.disconnectSignalR();
    if (this.countdownInterval) {
      clearInterval(this.countdownInterval);
    }
    if (this.questionTimerInterval) {
      clearInterval(this.questionTimerInterval);
    }
    // ✅ Bug #3: Clear participant refresh interval
    if (this.participantRefreshInterval) {
      clearInterval(this.participantRefreshInterval);
    }
  }

  /**
   * Load session data and questions from backend
   */
  private async loadSessionData() {
    try {
      console.log('[HostLobby] Loading session data for code:', this.sessionCode());
      
      // Get session data using the host endpoint (Area-based route)
      const sessionResponse = await fetch(`http://localhost:5195/api/Host/QuizSession/by-code/${this.sessionCode()}`);
      
      if (!sessionResponse.ok) {
        console.error('[HostLobby] Session fetch failed:', sessionResponse.status, sessionResponse.statusText);
        throw new Error(`Failed to fetch session: ${sessionResponse.statusText}`);
      }
      
      const session = await sessionResponse.json();
      console.log('[HostLobby] Session data:', session);
      
      this.sessionId.set(session.sessionId);
      this.quizId.set(session.quizId);
      
      // Store sessionId in localStorage for leaderboard component
      localStorage.setItem('currentSessionId', session.sessionId.toString());
      console.log('[HostLobby] Stored sessionId in localStorage:', session.sessionId);
      
      // ✅ SET LEADERBOARD SETTINGS FROM SESSION DATA
      if (session.showLeaderboardAfterQuestion !== undefined) {
        this.showLeaderboardAfterQuestion.set(session.showLeaderboardAfterQuestion);
        console.log('[HostLobby] ShowLeaderboardAfterQuestion:', session.showLeaderboardAfterQuestion);
      }
      if (session.showLeaderboardAtEndOnly !== undefined) {
        this.showLeaderboardAtEndOnly.set(session.showLeaderboardAtEndOnly);
        console.log('[HostLobby] ShowLeaderboardAtEndOnly:', session.showLeaderboardAtEndOnly);
      }
      
      // Get quiz questions using the correct Area-based route
      const questionsResponse = await fetch(`http://localhost:5195/api/Participate/Session/${session.sessionId}/questions`);
      
      if (!questionsResponse.ok) {
        console.error('[HostLobby] Questions fetch failed:', questionsResponse.status, questionsResponse.statusText);
        throw new Error(`Failed to fetch questions: ${questionsResponse.statusText}`);
      }
      
      const data = await questionsResponse.json();
      console.log('[HostLobby] Questions data:', data);
      console.log('[HostLobby] Questions array:', data.questions);
      
      this.sessionData.set({
        sessionId: session.sessionId,
        sessionCode: session.sessionCode || this.sessionCode(),
        quizName: data.quizTitle || session.quizName || 'Quiz',
        startedAt: session.startedAt,
        endedAt: session.endedAt,
        status: session.status || 'Active',
        totalQuestions: data.questions?.length || 0
      });
      
      // Map questions
      const questions: QuestionData[] = data.questions?.map((q: any, index: number) => ({
        questionId: q.questionId,
        questionText: q.questionText,
        timerSeconds: q.timerSeconds || 30,
        questionNumber: index + 1
      })) || [];
      
      this.allQuestions.set(questions);
      console.log('[HostLobby] Loaded questions:', questions.length);
      
      // Fetch current participant count
      try {
        const participantsResponse = await fetch(`http://localhost:5195/api/Host/QuizSession/${session.sessionId}/participants/count`);
        if (participantsResponse.ok) {
          const countData = await participantsResponse.json();
          const initialCount = countData.count || countData.participantCount || 0;
          console.log('[HostLobby] Initial participant count:', initialCount);
          this.participantProgress.update(p => ({
            ...p,
            totalParticipants: initialCount
          }));
        }
      } catch (error) {
        console.warn('[HostLobby] Could not fetch participant count:', error);
        // Will rely on SignalR update instead
      }
      
      if (questions.length > 0) {
        this.currentQuestion.set(questions[0]);
        this.currentQuestionId.set(questions[0].questionId);
        
        // ✅ CHECK IF TIMER DATA EXISTS IN SESSION (quiz already started)
        if (session.currentQuestionId && session.currentQuestionStartTime && session.timerDurationSeconds) {
          console.log('[HostLobby] Quiz already in progress - syncing timer from session data');
          
          // Calculate remaining time from session data
          const startTime = new Date(session.currentQuestionStartTime).getTime();
          const now = Date.now();
          const elapsed = (now - startTime) / 1000; // seconds
          const remaining = Math.max(0, Math.floor(session.timerDurationSeconds - elapsed));
          
          // Find the current question from session
          const currentQ = questions.find(q => q.questionId === session.currentQuestionId);
          if (currentQ) {
            this.currentQuestion.set(currentQ);
            this.currentQuestionId.set(currentQ.questionId);
          }
          
          this.questionTimer.set({
            questionId: session.currentQuestionId,
            remainingSeconds: remaining,
            totalSeconds: session.timerDurationSeconds
          });
          
          console.log('[HostLobby] Timer synced from session - Remaining:', remaining, 'Total:', session.timerDurationSeconds);
        } else {
          // No timer data in session, use default from question
          this.questionTimer.set({
            questionId: questions[0].questionId,
            remainingSeconds: questions[0].timerSeconds,
            totalSeconds: questions[0].timerSeconds
          });
          console.log('[HostLobby] Set default timer from question:', questions[0].timerSeconds);
        }
        
        const currentQ = this.currentQuestion();
        console.log('[HostLobby] Set current question:', currentQ?.questionText || 'N/A');
      }
      
      // Check if quiz has started
      if (session.startedAt) {
        const startTime = new Date(session.startedAt).getTime();
        const now = Date.now();
        
        if (startTime <= now) {
          console.log('[HostLobby] Quiz already started');
          this.quizStarted.set(true);
          this.waitingForStart.set(false);
        } else {
          // Calculate countdown
          const secondsUntilStart = Math.floor((startTime - now) / 1000);
          console.log('[HostLobby] Quiz starts in', secondsUntilStart, 'seconds');
          this.countdown.set(secondsUntilStart);
          this.waitingForStart.set(true);
          this.quizStarted.set(false);
          this.startCountdown();
        }
      } else {
        console.log('[HostLobby] No start time set, entering waiting mode with default countdown');
        // No start time set, quiz is waiting to be started manually
        this.countdown.set(300); // 5 minutes default
        this.waitingForStart.set(true);
        this.quizStarted.set(false);
        this.startCountdown();
      }
    } catch (error) {
      console.error('[HostLobby] Failed to load session data:', error);
      this.snackBar.open('⚠️ Failed to load session data', 'Close', { duration: 4000 });
    }
  }

  /**
   * Start countdown timer to quiz start
   */
  private startCountdown() {
    console.log('[HostLobby] Starting countdown timer with initial value:', this.countdown());
    
    // Clear any existing interval
    if (this.countdownInterval) {
      clearInterval(this.countdownInterval);
    }
    
    this.countdownInterval = setInterval(async () => {
      const current = this.countdown();
      if (current <= 0) {
        console.log('[HostLobby] Countdown finished - starting quiz');
        clearInterval(this.countdownInterval);
        this.waitingForStart.set(false);
        this.quizStarted.set(true);
        
        // Always call forceStartQuiz to notify backend and participants
        await this.forceStartQuiz();
      } else {
        this.countdown.set(current - 1);
      }
    }, 1000);
  }

  /**
   * Start question timer with broadcast
   */
  private async startQuestionTimer() {
    console.log('[HostLobby] Starting question timer for question:', this.currentQuestionId());
    
    // Clear any existing timer
    if (this.questionTimerInterval) {
      clearInterval(this.questionTimerInterval);
      this.questionTimerInterval = null;
    }
    
    const currentQuestion = this.currentQuestion();
    if (!currentQuestion) {
      console.error('[HostLobby] No current question to start timer for');
      return;
    }
    
    const timerSeconds = currentQuestion.timerSeconds || 30;
    const questionId = currentQuestion.questionId;
    
    console.log('[HostLobby] Timer initialized:', timerSeconds, 'seconds for question', questionId);
    
    // Set initial timer state
    this.questionTimer.set({
      questionId: questionId,
      remainingSeconds: timerSeconds,
      totalSeconds: timerSeconds
    });
    
    // Broadcast initial timer to participants
    try {
      if (this.hubConnection && this.connectionStatus() === 'connected') {
        await this.hubConnection.invoke('BroadcastTimer', 
          this.sessionCode(), 
          questionId, 
          timerSeconds, 
          timerSeconds
        );
        console.log('[HostLobby] Initial timer broadcast sent');
      }
    } catch (error) {
      console.error('[HostLobby] Failed to broadcast initial timer:', error);
    }
    
    // Start countdown interval
    this.questionTimerInterval = setInterval(async () => {
      const currentTimer = this.questionTimer();
      
      if (currentTimer.questionId !== questionId) {
        console.log('[HostLobby] Timer question mismatch, stopping interval');
        clearInterval(this.questionTimerInterval);
        this.questionTimerInterval = null;
        return;
      }
      
      const newRemaining = currentTimer.remainingSeconds - 1;
      
      if (newRemaining < 0) {
        console.log('[HostLobby] ⏰ Timer expired!');
        clearInterval(this.questionTimerInterval);
        this.questionTimerInterval = null;
        
        // Set to 0 to show timer expired
        this.questionTimer.set({
          questionId: questionId,
          remainingSeconds: 0,
          totalSeconds: currentTimer.totalSeconds
        });
        
        // Broadcast final timer state (0 seconds)
        try {
          if (this.hubConnection && this.connectionStatus() === 'connected') {
            await this.hubConnection.invoke('BroadcastTimer', 
              this.sessionCode(), 
              questionId, 
              0, 
              currentTimer.totalSeconds
            );
          }
        } catch (error) {
          console.error('[HostLobby] Failed to broadcast final timer:', error);
        }
        
        // Handle timer expiry (show leaderboard, advance question)
        await this.handleTimerExpiry();
        return;
      }
      
      // Update local timer
      this.questionTimer.set({
        questionId: questionId,
        remainingSeconds: newRemaining,
        totalSeconds: currentTimer.totalSeconds
      });
      
      // Broadcast timer update to participants every second
      try {
        if (this.hubConnection && this.connectionStatus() === 'connected') {
          await this.hubConnection.invoke('BroadcastTimer', 
            this.sessionCode(), 
            questionId, 
            newRemaining, 
            currentTimer.totalSeconds
          );
          
          // Log every 10 seconds or when time is low
          if (newRemaining % 10 === 0 || newRemaining <= 5) {
            console.log('[HostLobby] Timer broadcast:', newRemaining, 's remaining');
          }
        }
      } catch (error) {
        console.error('[HostLobby] Failed to broadcast timer update:', error);
      }
    }, 1000);
    
    console.log('[HostLobby] Question timer interval started');
  }

  /**
   * Initialize SignalR connection for host lobby
   */
  private async initializeSignalR() {
    try {
      this.connectionStatus.set('connecting');
      
      this.hubConnection = new signalR.HubConnectionBuilder()
        .withUrl('http://localhost:5195/quizSessionHub', {
          accessTokenFactory: () => this.authService.getToken() || '',
          skipNegotiation: true,
          transport: signalR.HttpTransportType.WebSockets
        })
        .withAutomaticReconnect()
        .configureLogging(signalR.LogLevel.Information)
        .build();

      // Add reconnection event handlers
      this.hubConnection.onreconnecting((error: Error | undefined) => {
        console.warn('⚠️ [DEBUG] SignalR reconnecting...');
        console.warn('   - Error:', error);
        console.warn('   - Session code:', this.sessionCode());
        this.connectionStatus.set('connecting');
        this.snackBar.open('⚠️ Reconnecting...', 'Close', { duration: 2000 });
      });

      this.hubConnection.onreconnected(async (connectionId: string | undefined) => {
        console.log('✅ [DEBUG] SignalR reconnected!');
        console.log('   - Connection ID:', connectionId);
        console.log('   - Session code:', this.sessionCode());
        this.connectionStatus.set('connected');
        
        // Rejoin groups after reconnection
        try {
          console.log('📡 [DEBUG] Rejoining session groups...');
          await this.hubConnection!.invoke('JoinHostSession', this.sessionCode());
          console.log('✅ [DEBUG] Rejoined host session group');
          await this.hubConnection!.invoke('JoinSession', this.sessionCode());
          console.log('✅ [DEBUG] Rejoined regular session group');
          this.snackBar.open('✅ Reconnected successfully', 'Close', { duration: 2000 });
        } catch (error) {
          console.error('❌ [DEBUG] Failed to rejoin after reconnection:', error);
        }
      });

      this.hubConnection.onclose((error: Error | undefined) => {
        console.error('❌ [DEBUG] SignalR connection closed!');
        console.error('   - Error:', error);
        console.error('   - Session code:', this.sessionCode());
        console.error('   - Was connected:', this.connectionStatus() === 'connected');
        this.connectionStatus.set('disconnected');
        this.snackBar.open('⚠️ Connection lost - Please refresh the page', 'Close', { duration: 5000 });
      });

      // Register event handlers
      this.registerSignalRHandlers();

      // Start connection
      await this.hubConnection.start();
      console.log('[HostLobby] SignalR connected');
      
      // Check if host is already present (rejoining)
      await this.hubConnection.invoke('CheckHostPresence', this.sessionCode());
      
      // Join session as host (join host-specific group)
      await this.hubConnection.invoke('JoinHostSession', this.sessionCode());
      console.log('[HostLobby] Joined host session group - switching to MANUAL mode');
      
      // Also join regular session group to receive QuizStarted events
      await this.hubConnection.invoke('JoinSession', this.sessionCode());
      console.log('[HostLobby] Joined regular session group');
      
      this.connectionStatus.set('connected');
      
      // ✅ Bug #2: Fetch participant list immediately after connection
      console.log('[HostLobby] ✅ Fetching initial participant list...');
      await this.loadParticipantDetails();
      
      // ✅ Bug #3: Start periodic participant refresh for activity sync
      this.startParticipantRefresh();
      
      this.snackBar.open('🎮 Connected to quiz session', 'Close', { duration: 3000 });
    } catch (error) {
      console.error('[HostLobby] SignalR connection failed:', error);
      this.connectionStatus.set('disconnected');
      this.snackBar.open('⚠️ Failed to connect to quiz session', 'Close', { duration: 4000 });
    }
  }

  /**
   * Register SignalR event handlers
   */
  private registerSignalRHandlers() {
    if (!this.hubConnection) return;

    // Listen for host presence status (when rejoining mid-session)
    this.hubConnection.on('HostPresenceStatus', (data: any) => {
      console.log('[HostLobby] Host presence status received:', data);
      const hostPresent = data.HostPresent || data.hostPresent;
      const mode = data.Mode || data.mode || 'auto';
      
      if (!hostPresent) {
        // No other host present, we are in control
        this.mode.set('manual');
        this.hostJustJoined.set(false);
      }
    });

    // Listen for session state sync (current question, settings, etc.)
    this.hubConnection.on('SessionStateSync', (data: any) => {
      console.log('[HostLobby] Session state sync received:', data);
      const showAfterQuestion = data.ShowLeaderboardAfterQuestion ?? data.showLeaderboardAfterQuestion ?? false;
      const showAtEndOnly = data.ShowLeaderboardAtEndOnly ?? data.showLeaderboardAtEndOnly ?? false;
      const currentQuestionId = data.CurrentQuestionId ?? data.currentQuestionId;
      const remainingSeconds = data.RemainingSeconds ?? data.remainingSeconds ?? 0;
      const totalSeconds = data.TotalSeconds ?? data.totalSeconds ?? 0;
      
      this.showLeaderboardAfterQuestion.set(showAfterQuestion);
      this.showLeaderboardAtEndOnly.set(showAtEndOnly);
      this.mode.set('manual'); // Host joined, switch to manual
      this.hostJustJoined.set(true);
      
      // If there's a current question, sync to it
      if (currentQuestionId) {
        const question = this.allQuestions().find(q => q.questionId === currentQuestionId);
        if (question) {
          this.currentQuestion.set(question);
          this.currentQuestionId.set(currentQuestionId);
          
          // ✅ SYNC TIMER STATE
          this.questionTimer.set({
            questionId: currentQuestionId,
            remainingSeconds: Math.max(0, remainingSeconds),
            totalSeconds: totalSeconds > 0 ? totalSeconds : question.timerSeconds
          });
          
          console.log('[HostLobby] Synced to current question:', question.questionNumber, 'Timer:', remainingSeconds, '/', totalSeconds);
          
          // If quiz is active and timer is running, ensure we're in started state
          if (totalSeconds > 0 && remainingSeconds > 0) {
            this.quizStarted.set(true);
            this.waitingForStart.set(false);
          }
        }
      }
      
      this.snackBar.open('🎮 Switched to MANUAL mode - You are now in control', 'Close', { duration: 4000 });
    });

    // Listen for submission progress updates
    this.hubConnection.on('SubmissionProgressUpdate', (data: any) => {
      console.log('[HostLobby] Submission progress received:', data);
      const percentage = data.Percentage || data.percentage || 0;
      const totalParticipants = data.TotalParticipants || data.totalParticipants || 0;
      const submittedCount = data.SubmittedCount || data.submittedCount || 0;
      const questionId = data.QuestionId || data.questionId;
      
      // Only update if it's for the current question
      if (questionId === this.currentQuestionId()) {
        this.participantProgress.set({
          totalParticipants: totalParticipants,
          submittedCount: submittedCount,
          percentage: Math.round(percentage)
        });
        
        // ✅ Bug #3: Refresh participant details to show updated activity counts
        this.loadParticipantDetails();
        console.log('[HostLobby] ✅ Participant details refreshed after submission update');
        console.log('[HostLobby] Updated progress:', submittedCount, '/', totalParticipants, '(', percentage, '%)');
      }
    });

    // NOTE: Host does NOT listen to LiveTimerUpdate - it manages its own timer via setInterval
    // Only participants listen to LiveTimerUpdate/BroadcastTimer to sync with host
    // The host broadcasts timer updates to participants every second via BroadcastTimer in startQuestionTimer()
    
    /* DISABLED: Host manages its own timer
    this.hubConnection.on('LiveTimerUpdate', (data: any) => {
      const questionId = data.QuestionId || data.questionId;
      const remaining = data.RemainingSeconds || data.remainingSeconds || 0;
      const total = data.TotalSeconds || data.totalSeconds || 0;
      
      if (remaining % 10 === 0 || remaining <= 5) {
        console.log('[HostLobby] LiveTimerUpdate:', {
          questionId,
          remaining,
          total,
          currentQuestionId: this.currentQuestionId(),
          matches: questionId === this.currentQuestionId()
        });
      }
      
      if (questionId === this.currentQuestionId()) {
        this.questionTimer.set({
          questionId: questionId,
          remainingSeconds: remaining,
          totalSeconds: total
        });
      } else {
        console.warn('[HostLobby] ⚠️ Timer update for different question! Current:', this.currentQuestionId(), 'Update for:', questionId);
      }
    });
    */

    // Listen for quiz end confirmation (host-specific)
    this.hubConnection.on('QuizEndedConfirmation', (data: any) => {
      console.log('[HostLobby] Quiz ended confirmation received:', data);
      // Don't show snackbar here - it's already shown in manualEndQuiz
      // Just ensure state is set
      if (!this.quizEnded()) {
        this.quizEnded.set(true);
      }
    });

    // Listen for participant count updates
    this.hubConnection.on('ParticipantCountUpdated', (count: number) => {
      const current = this.participantProgress();
      this.participantProgress.set({
        ...current,
        totalParticipants: count
      });
      console.log('[HostLobby] Participant count:', count);
      
      // Refresh participant list to show new participants
      this.loadParticipantDetails();
    });

    // Listen for quiz started confirmation
    this.hubConnection.on('QuizStarted', async (sessionCode: string) => {
      console.log('[HostLobby] QuizStarted event received for:', sessionCode);
      this.waitingForStart.set(false);
      this.quizStarted.set(true);
      if (this.countdownInterval) {
        clearInterval(this.countdownInterval);
      }
      // Load participant details
      await this.loadParticipantDetails();
      // Start timer for first question
      if (this.currentQuestion()) {
        await this.startQuestionTimer();
      }
      console.log('[HostLobby] State updated - waiting:', this.waitingForStart(), 'started:', this.quizStarted());
    });

    // ✅ Listen for successful join confirmations
    this.hubConnection.on('JoinedHostSession', (sessionCode: string) => {
      console.log('[HostLobby] Joined host session confirmed:', sessionCode);
    });

    this.hubConnection.on('JoinedSession', (sessionCode: string) => {
      console.log('[HostLobby] Joined regular session confirmed:', sessionCode);
    });

    this.hubConnection.on('SessionSync', (data: any) => {
      console.log('[HostLobby] Session sync received:', data);
    });

    // ✅ Listen for navigation events
    this.hubConnection.on('ForceNavigateToQuestion', (data: any) => {
      console.log('[HostLobby] ===== FORCE NAVIGATE RECEIVED =====');
      console.log('[HostLobby] Data:', JSON.stringify(data, null, 2));
      
      const questionId = data.QuestionId || data.questionId;
      const timerSeconds = data.TimerSeconds || data.timerSeconds;
      
      if (questionId) {
        const question = this.allQuestions().find(q => q.questionId === questionId);
        if (question) {
          // Update current question state
          this.currentQuestion.set(question);
          this.currentQuestionId.set(questionId);
          
          // ✅ CRITICAL: Initialize timer for the new question
          if (timerSeconds) {
            this.questionTimer.set({
              questionId: questionId,
              remainingSeconds: timerSeconds,
              totalSeconds: timerSeconds
            });
            console.log('[HostLobby] ✅ Timer initialized for Q', question.questionNumber, ':', timerSeconds, 's');
          }
          
          // Reload participant details when navigating to new question
          this.loadParticipantDetails();
          console.log('[HostLobby] ✅ Navigated to question', question.questionNumber);
        } else {
          console.error('[HostLobby] ❌ Question not found with ID:', questionId);
        }
      } else {
        console.error('[HostLobby] ❌ No questionId in ForceNavigateToQuestion event');
      }
    });

    this.hubConnection.on('NavigationCommandSent', (questionId: number) => {
      console.log('[HostLobby] Navigation command confirmed for question:', questionId);
    });

    this.hubConnection.on('TimerSync', (data: any) => {
      console.log('[HostLobby] Timer sync received:', data);
      const questionId = data.QuestionId || data.questionId;
      const remaining = data.RemainingSeconds || data.remainingSeconds || 0;
      const total = data.TotalSeconds || data.totalSeconds || 0;
      
      if (questionId === this.currentQuestionId()) {
        this.questionTimer.set({
          questionId: questionId,
          remainingSeconds: remaining,
          totalSeconds: total
        });
      }
    });

    // Listen for participant details
    this.hubConnection.on('ParticipantDetails', (data: any) => {
      console.log('[HostLobby] Participant details received:', data);
      const participants = data.Participants || data.participants || [];
      console.log('[HostLobby] Setting participant list, count:', participants.length);
      this.participantList.set(participants);
      console.log('[HostLobby] Participant list updated successfully');
    });

    // Listen for leaderboard display duration updates
    this.hubConnection.on('LeaderboardDurationUpdated', (data: any) => {
      console.log('[HostLobby] Leaderboard display duration updated:', data);
      const duration = data.DurationSeconds || data.durationSeconds;
      if (duration) {
        this.leaderboardDisplayDuration.set(duration);
      }
    });

    // Listen for leaderboard setting updates (show after question / show at end only)
    this.hubConnection.on('LeaderboardSettingUpdated', (data: any) => {
      console.log('[HostLobby] Leaderboard settings updated:', data);
      const showAfterQuestion = data.ShowAfterQuestion ?? data.showAfterQuestion ?? false;
      const showAtEndOnly = data.ShowAtEndOnly ?? data.showAtEndOnly ?? false;
      
      this.showLeaderboardAfterQuestion.set(showAfterQuestion);
      this.showLeaderboardAtEndOnly.set(showAtEndOnly);
      
      console.log('[HostLobby] Settings synced - AfterQuestion:', showAfterQuestion, 'EndOnly:', showAtEndOnly);
    });

    // ==================== LEADERBOARD OVERLAY EVENTS ====================
    
    // Listen for Dynamic Top-N Leaderboard updates
    this.hubConnection.on('LeaderboardUpdateTopN', (data: any) => {
      console.log('[HostLobby] 🎮 Top-N Leaderboard Update received - showing overlay for host:', data);
      // Show overlay for host with full participant data
      this.interactiveOverlayData.set(data);
      this.interactiveOverlayType.set('topn');
      this.showInteractiveOverlay.set(true);
    });

    // Listen for Podium reveal
    this.hubConnection.on('ShowPodium', (data: any) => {
      console.log('[HostLobby] 🏆 Podium Leaderboard received - showing overlay for host:', data);
      // Show overlay for host with full participant data
      this.interactiveOverlayData.set(data);
      this.interactiveOverlayType.set('podium');
      this.showInteractiveOverlay.set(true);
    });

    // Listen for Progressive Leaderboard updates
    this.hubConnection.on('LeaderboardUpdateProgressive', (data: any) => {
      console.log('[HostLobby] 🔥 Progressive Leaderboard Update received - showing overlay for host:', data);
      // Show overlay for host with full participant data
      this.interactiveOverlayData.set(data);
      this.interactiveOverlayType.set('progressive');
      this.showInteractiveOverlay.set(true);
    });

    // Listen for Category Leaderboard updates
    this.hubConnection.on('LeaderboardUpdateCategory', (data: any) => {
      console.log('[HostLobby] 📊 Category Leaderboard Update received - showing overlay for host:', data);
      // Show overlay for host with full participant data
      this.interactiveOverlayData.set(data);
      this.interactiveOverlayType.set('category');
      this.showInteractiveOverlay.set(true);
    });

    // ==================== OPTION BAR GRAPH & PERSONAL RANK EVENTS ====================
    
    // Listen for Option Counts Update (for host preview)
    this.hubConnection.on('OptionCountsUpdate', (data: any) => {
      console.log('[HostLobby] 📊 Option Counts Update received - showing overlay for host:', data);
      // Show overlay for host with full participant data
      this.interactiveOverlayData.set(data);
      this.interactiveOverlayType.set('option-bar');
      this.showInteractiveOverlay.set(true);
    });

    // Listen for Personal Rank Update (for monitoring)
    this.hubConnection.on('PersonalRankUpdate', (data: any) => {
      console.log('[HostLobby] 🏅 Personal Rank Update broadcasted:', data);
      // Host doesn't need to do anything with this, but log for monitoring
    });

    // ==================== END NEW EVENTS ====================

    // Listen for QuizEnded event (when last question timer expires)
    this.hubConnection.on('QuizEnded', (data: any) => {
      console.log('[HostLobby] ===== QUIZ AUTO-ENDED (Last Question Timer Expired) =====');
      console.log('[HostLobby] Data:', data);
      
      this.quizEnded.set(true);
      this.quizStarted.set(false);
      
      // Stop any timers
      if (this.countdownInterval) {
        clearInterval(this.countdownInterval);
        this.countdownInterval = null;
      }
      if (this.questionTimerInterval) {
        clearInterval(this.questionTimerInterval);
        this.questionTimerInterval = null;
      }
      
      this.snackBar.open('🏁 Quiz completed! Redirecting to results...', 'Close', { duration: 3000 });
      
      console.log('[HostLobby] ✅ Quiz status updated to completed');
      
      // Auto-navigate to results after quiz ends
      setTimeout(() => {
        this.router.navigate(['/results-analysis'], {
          queryParams: { sessionCode: this.sessionCode() }
        });
      }, 1500);
    });

    // Listen for ShowLeaderboardAtEnd event
    this.hubConnection.on('ShowLeaderboardAtEnd', (data: any) => {
      console.log('[HostLobby] ===== FINAL LEADERBOARD SHOWN =====');
      console.log('[HostLobby] Leaderboard data:', data);
      
      this.quizEnded.set(true);
      
      this.snackBar.open('🏆 Final leaderboard displayed to participants', 'Close', { duration: 3000 });
    });
  }

  /*
  // REMOVED: Force navigation causes duplicate submissions
  async forceNavigate(questionIdOrNumber: number) {
    if (!this.hubConnection || this.connectionStatus() !== 'connected') {
      this.snackBar.open('⚠️ Not connected to session', 'Close', { duration: 3000 });
      return;
    }

    try {
      console.log('[HostLobby] Force navigate to:', questionIdOrNumber);
      console.log('[HostLobby] Available questions:', this.allQuestions());
      
      // Find the question - could be by ID or by question number (1-indexed)
      let question = this.allQuestions().find(q => q.questionId === questionIdOrNumber);
      
      if (!question) {
        // Try finding by question number instead
        question = this.allQuestions().find(q => q.questionNumber === questionIdOrNumber);
      }
      
      if (!question) {
        console.error('[HostLobby] Question not found:', questionIdOrNumber);
        this.snackBar.open(`⚠️ Question ${questionIdOrNumber} not found`, 'Close', { duration: 3000 });
        return;
      }
      
      await this.hubConnection.invoke('ForceNavigate', this.sessionCode(), question.questionId);
      
      // Also send initial timer to sync immediately
      await this.hubConnection.invoke('BroadcastTimer', 
        this.sessionCode(), 
        question.questionId, 
        question.timerSeconds, 
        question.timerSeconds
      );
      console.log('[HostLobby] Sent initial timer sync for question', question.questionNumber);
      
      this.currentQuestionId.set(question.questionId);
      this.currentQuestion.set(question);
      
      // Reset participant progress for new question
      this.participantProgress.update(p => ({
        ...p,
        submittedCount: 0,
        percentage: 0
      }));
      
      // Start/reset the question timer
      this.questionTimer.set({
        questionId: question.questionId,
        remainingSeconds: question.timerSeconds,
        totalSeconds: question.timerSeconds
      });
      await this.startQuestionTimer();
      
      this.snackBar.open(`✅ All participants moved to Question ${question.questionNumber}`, 'Close', { duration: 3000 });
    } catch (error) {
      console.error('[HostLobby] Force navigate failed:', error);
      this.snackBar.open('⚠️ Failed to force navigate', 'Close', { duration: 3000 });
    }
  }
  */

  /**
   * Force start the quiz (manual mode)
   */
  async forceStartQuiz() {
    if (!this.hubConnection || this.connectionStatus() !== 'connected') {
      this.snackBar.open('⚠️ Not connected to session', 'Close', { duration: 3000 });
      return;
    }

    try {
      console.log('[HostLobby] Force starting quiz for session:', this.sessionCode());
      
      // Update session startedAt in backend and notify all participants
      // Pass TRUE for isForceStart parameter to override scheduled start time
      await this.hubConnection.invoke('NotifyQuizStart', this.sessionCode(), true);
      
      this.waitingForStart.set(false);
      this.quizStarted.set(true);
      
      if (this.countdownInterval) {
        clearInterval(this.countdownInterval);
      }
      
      // Start the first question timer immediately after quiz starts
      if (this.currentQuestion()) {
        console.log('[HostLobby] Starting timer for first question');
        await this.startQuestionTimer();
      }
      
      this.snackBar.open('🚀 Quiz FORCE STARTED! Start time updated to NOW.', 'Close', { duration: 4000 });
      console.log('[HostLobby] Quiz force started successfully');
    } catch (error) {
      console.error('[HostLobby] Force start failed:', error);
      this.snackBar.open('⚠️ Failed to start quiz', 'Close', { duration: 3000 });
    }
  }

  /**
   * Handle timer expiration - show leaderboard if enabled, then move to next question
   */
  private async handleTimerExpiry() {
    console.log('[HostLobby] ===== TIMER EXPIRED =====');
    console.log('[HostLobby] ⏰ Timer expired for question', this.currentQuestionNumber());
    console.log('[HostLobby] Show leaderboard after question:', this.showLeaderboardAfterQuestion());
    
    try {
      // Check if this is the last question
      const currentNum = this.currentQuestionNumber();
      const total = this.totalQuestions();
      
      console.log('[HostLobby] Current:', currentNum, 'Total:', total);
      
      if (currentNum >= total) {
        console.log('[HostLobby] Last question completed, ending quiz...');
        
        // Broadcast final leaderboard to participants if enabled (NO HOST POPUP)
        if (this.showLeaderboardAfterQuestion() && this.sessionId() && this.currentQuestionId()) {
          console.log('[HostLobby] 📊 Broadcasting final leaderboard to participants only...');
          
          // Broadcast final leaderboard to participants
          if (this.hubConnection && this.connectionStatus() === 'connected') {
            const duration = this.leaderboardDisplayDuration();
            try {
              await this.hubConnection.invoke('ShowLeaderboardAfterQuestion', 
                this.sessionCode(), 
                this.currentQuestionId(), 
                duration
              );
              
              // Wait for participant display duration
              await new Promise(resolve => setTimeout(resolve, duration * 1000));
            } catch (error) {
              console.error('[HostLobby] Failed to broadcast final leaderboard:', error);
            }
          }
        }
        
        await this.manualEndQuiz(true); // Skip confirmation for auto-end
      } else {
        // ✅ MANUAL MODE: Timer expired, broadcast enabled leaderboards to participants
        console.log('[HostLobby] Timer expired - checking enabled leaderboard types for broadcasting');
        
        // Check connection status before broadcasting
        if (this.hubConnection && this.connectionStatus() === 'connected' && this.sessionId() && this.currentQuestionId()) {
          
          // ALWAYS broadcast Option Bar Graph first (participants will see it for 10 seconds)
          console.log('[HostLobby] 📊 Broadcasting Option Bar Graph to all participants...');
          try {
            await this.hubConnection.invoke('BroadcastOptionCounts', this.sessionId(), this.currentQuestionId());
            
            // Fetch and show option bar data for host immediately
            console.log('[HostLobby] 📊 Fetching Option Bar data for host display...');
            const optionData = await this.http.get(`${environment.apiUrl}/Host/Leaderboard/option-counts/${this.sessionId()}/${this.currentQuestionId()}`).toPromise();
            this.interactiveOverlayData.set(optionData);
            this.interactiveOverlayType.set('option-bar');
            this.showInteractiveOverlay.set(true);
          } catch (error) {
            console.error('[HostLobby] Failed to broadcast/fetch Option Counts:', error);
          }
          
          // Wait 10 seconds before broadcasting leaderboard type (so option bar displays fully)
          console.log('[HostLobby] ⏳ Waiting 10 seconds for Option Bar display...');
          await new Promise(resolve => setTimeout(resolve, 10000));
          
          console.log('[HostLobby] ✅ Option Bar period complete, now broadcasting leaderboard type...');
          
          // Close option bar overlay for host
          this.showInteractiveOverlay.set(false);
          
          // Broadcast specific leaderboard type that is toggled ON (shown after 10 sec option bar)
          
          // Broadcast Top-N Leaderboard if toggled
          if (this.showTopNLeaderboard()) {
            console.log('[HostLobby] 🎮 Broadcasting Top-N Leaderboard to participants (toggle enabled)...');
            try {
              await this.hubConnection.invoke('BroadcastTopNLeaderboard', this.sessionId(), 10);
              
              // Fetch and show Top-N data for host
              console.log('[HostLobby] 🎮 Fetching Top-N data for host display...');
              const topNData = await this.http.get(`${environment.apiUrl}/Host/Leaderboard/top-n/${this.sessionId()}/10`).toPromise();
              this.interactiveOverlayData.set(topNData);
              this.interactiveOverlayType.set('topn');
              this.showInteractiveOverlay.set(true);
            } catch (error) {
              console.error('[HostLobby] Failed to broadcast/fetch Top-N:', error);
            }
          }
          
          // Broadcast Progressive Leaderboard if toggled
          else if (this.showProgressiveLeaderboard()) {
            console.log('[HostLobby] 🔥 Broadcasting Progressive Leaderboard to participants (toggle enabled)...');
            try {
              await this.hubConnection.invoke('BroadcastProgressiveLeaderboard', this.sessionId());
              
              // Fetch and show Progressive data for host
              console.log('[HostLobby] 🔥 Fetching Progressive data for host display...');
              const progressiveData = await this.http.get(`${environment.apiUrl}/Host/Leaderboard/progressive/${this.sessionId()}`).toPromise();
              this.interactiveOverlayData.set(progressiveData);
              this.interactiveOverlayType.set('progressive');
              this.showInteractiveOverlay.set(true);
            } catch (error) {
              console.error('[HostLobby] Failed to broadcast/fetch Progressive:', error);
            }
          }
          
          // Broadcast Category Leaderboard if toggled
          else if (this.showCategoryLeaderboard()) {
            console.log('[HostLobby] 📊 Broadcasting Category Leaderboard to participants (toggle enabled)...');
            try {
              await this.hubConnection.invoke('BroadcastCategoryLeaderboard', this.sessionId());
              
              // Fetch and show Category data for host
              console.log('[HostLobby] 📊 Fetching Category data for host display...');
              const categoryData = await this.http.get(`${environment.apiUrl}/Host/Leaderboard/category/${this.sessionId()}`).toPromise();
              this.interactiveOverlayData.set(categoryData);
              this.interactiveOverlayType.set('category');
              this.showInteractiveOverlay.set(true);
            } catch (error) {
              console.error('[HostLobby] Failed to broadcast/fetch Category:', error);
            }
          }
          
          // If showLeaderboardAfterQuestion is enabled but no specific type, broadcast full leaderboard
          else if (this.showLeaderboardAfterQuestion()) {
            console.log('[HostLobby] 📊 Broadcasting Full Leaderboard to participants (default enabled)...');
            try {
              await this.hubConnection.invoke('ShowLeaderboardAfterQuestion', 
                this.sessionCode(), 
                this.currentQuestionId(), 
                0 // Manual mode - no auto-close
              );
              
              // Fetch and show full leaderboard data for host
              console.log('[HostLobby] 📊 Fetching Full Leaderboard data for host display...');
              const fullData = await this.leaderboardService.getLeaderboard(this.sessionId()).toPromise();
              this.leaderboardData.set(fullData);
              this.showLeaderboardOverlay.set(true);
            } catch (error) {
              console.error('[HostLobby] Failed to broadcast/fetch Full Leaderboard:', error);
            }
          }
        } else {
          console.warn('[HostLobby] ⚠️ Cannot broadcast - Connection status:', this.connectionStatus(), 'Hub:', !!this.hubConnection);
        }
        
        console.log('[HostLobby] Timer expired - broadcasts complete, waiting for host to navigate');
      }
      console.log('[HostLobby] ===========================');
    } catch (error) {
      console.error('[HostLobby] Error handling timer expiry:', error);
      this.snackBar.open('⚠️ Error advancing question', 'Close', { duration: 3000 });
    }
  }

  /**
   * Navigate to the next question (used by Next Question button and timer expiry)
   * If showLeaderboard is true, displays leaderboard before navigating
   */
  async goToNextQuestion(showLeaderboard: boolean = false) {
    console.log('[HostLobby] ===== goToNextQuestion CALLED =====');
    console.log('[HostLobby] showLeaderboard parameter:', showLeaderboard);
    console.log('[HostLobby] showLeaderboardAfterQuestion():', this.showLeaderboardAfterQuestion());
    console.log('[HostLobby] Connection status:', this.connectionStatus());
    
    if (!this.hubConnection || this.connectionStatus() !== 'connected') {
      this.snackBar.open('⚠️ Not connected to session', 'Close', { duration: 3000 });
      return;
    }

    const currentNum = this.currentQuestionNumber();
    const total = this.totalQuestions();
    
    console.log('[HostLobby] Current question:', currentNum, '/ Total:', total);
    
    if (currentNum >= total) {
      this.snackBar.open('⚠️ Already at the last question', 'Close', { duration: 2000 });
      return;
    }

    try {
      // ✅ Close any visible leaderboard before navigating
      if (this.showLeaderboardOverlay()) {
        console.log('[HostLobby] Closing leaderboard overlay before navigation');
        this.showLeaderboardOverlay.set(false);
        this.leaderboardData.set(null);
      }
      
      const nextQuestionNum = currentNum + 1;
      const nextQuestion = this.allQuestions().find(q => q.questionNumber === nextQuestionNum);
      
      if (!nextQuestion) {
        console.error('[HostLobby] Next question not found:', nextQuestionNum);
        this.snackBar.open('⚠️ Next question not found', 'Close', { duration: 3000 });
        return;
      }
      
      console.log('[HostLobby] ===== NAVIGATING TO NEXT QUESTION =====');
      console.log('[HostLobby] From Q', currentNum, 'to Q', nextQuestionNum);
      console.log('[HostLobby] Question ID:', nextQuestion.questionId, 'Timer:', nextQuestion.timerSeconds);
      
      // 1. Broadcast ForceNavigate to all participants
      await this.hubConnection.invoke('ForceNavigate', this.sessionCode(), nextQuestion.questionId);
      console.log('[HostLobby] ✅ Sent ForceNavigate to participants');
      
      // 2. Update host's local state
      this.currentQuestionId.set(nextQuestion.questionId);
      this.currentQuestion.set(nextQuestion);
      
      // 3. Reset participant progress for new question
      this.participantProgress.update(p => ({
        ...p,
        submittedCount: 0,
        percentage: 0
      }));
      
      // 4. Initialize host's timer display
      this.questionTimer.set({
        questionId: nextQuestion.questionId,
        remainingSeconds: nextQuestion.timerSeconds,
        totalSeconds: nextQuestion.timerSeconds
      });
      
      // 5. Start the question timer countdown (this will broadcast to participants)
      console.log('[HostLobby] Starting question timer...');
      await this.startQuestionTimer();
      
      console.log('[HostLobby] ✅ Host state updated - Now on Question', nextQuestionNum);
      this.snackBar.open(`✅ Moved to Question ${nextQuestionNum}`, 'Close', { duration: 2000 });
      
      // 6. Reload participant details for the new question
      await this.loadParticipantDetails();
      
    } catch (error) {
      console.error('[HostLobby] Error navigating to next question:', error);
      this.snackBar.open('⚠️ Failed to navigate to next question', 'Close', { duration: 3000 });
    }
  }

  /**
   * Toggle between Auto and Manual mode
   */
  toggleMode() {
    const newMode = this.mode() === 'auto' ? 'manual' : 'auto';
    this.mode.set(newMode);
    
    const message = newMode === 'manual' 
      ? '🎮 Manual Mode: You control everything' 
      : '🤖 Auto Mode: Quiz runs automatically';
    
    this.snackBar.open(message, 'Close', { duration: 3000 });
  }

  /**
   * Toggle show leaderboard after each question
   */
  /**
   * Toggle show leaderboard after each question
   */
  async toggleShowAfterQuestion() {
    console.log('🔍 [DEBUG] toggleShowAfterQuestion called');
    console.log('🔍 [DEBUG] Current setting:', this.showLeaderboardAfterQuestion());
    console.log('🔍 [DEBUG] End-only setting:', this.showLeaderboardAtEndOnly());
    
    if (!this.hubConnection || this.connectionStatus() !== 'connected') {
      console.error('❌ [DEBUG] Not connected to session');
      this.snackBar.open('⚠️ Not connected to session', 'Close', { duration: 3000 });
      return;
    }

    try {
      const newSetting = !this.showLeaderboardAfterQuestion();
      console.log('📡 [DEBUG] New setting will be:', newSetting);
      
      // If enabling after-question, disable end-only mode
      if (newSetting) {
        console.log('🔧 [DEBUG] Disabling end-only mode');
        this.showLeaderboardAtEndOnly.set(false);
      }
      
      // Call backend to update setting
      console.log('📡 [DEBUG] Invoking SetShowLeaderboardAfterQuestion...');
      await this.hubConnection.invoke('SetShowLeaderboardAfterQuestion', this.sessionCode(), newSetting);
      console.log('✅ [DEBUG] Backend updated successfully');
      
      this.showLeaderboardAfterQuestion.set(newSetting);
      console.log('✅ [DEBUG] Local state updated to:', newSetting);
      
      const message = newSetting 
        ? '✅ Leaderboard will show after each question' 
        : '🔒 Leaderboard will NOT show after questions';
      this.snackBar.open(message, 'Close', { duration: 3000 });
    } catch (error) {
      console.error('❌ [DEBUG] Toggle show after question failed:', error);
      console.error('   - Error details:', JSON.stringify(error, null, 2));
      this.snackBar.open('⚠️ Failed to update setting', 'Close', { duration: 3000 });
    }
  }

  /**
   * Toggle show leaderboard at end only
   */
  async toggleShowAtEndOnly() {
    console.log('🔍 [DEBUG] toggleShowAtEndOnly called');
    console.log('🔍 [DEBUG] Current setting:', this.showLeaderboardAtEndOnly());
    console.log('🔍 [DEBUG] After-question setting:', this.showLeaderboardAfterQuestion());
    
    if (!this.hubConnection || this.connectionStatus() !== 'connected') {
      console.error('❌ [DEBUG] Not connected to session');
      this.snackBar.open('⚠️ Not connected to session', 'Close', { duration: 3000 });
      return;
    }

    try {
      const newSetting = !this.showLeaderboardAtEndOnly();
      console.log('📡 [DEBUG] New setting will be:', newSetting);
      
      // If enabling end-only, disable after-question mode
      if (newSetting) {
        console.log('🔧 [DEBUG] Disabling after-question mode');
        this.showLeaderboardAfterQuestion.set(false);
      }
      
      // Call backend to update setting
      console.log('📡 [DEBUG] Invoking SetShowLeaderboardAtEndOnly...');
      await this.hubConnection.invoke('SetShowLeaderboardAtEndOnly', this.sessionCode(), newSetting);
      console.log('✅ [DEBUG] Backend updated successfully');
      
      this.showLeaderboardAtEndOnly.set(newSetting);
      console.log('✅ [DEBUG] Local state updated to:', newSetting);
      
      const message = newSetting 
        ? '✅ Leaderboard will show only at quiz end' 
        : '🔒 End-only mode disabled';
      this.snackBar.open(message, 'Close', { duration: 3000 });
    } catch (error) {
      console.error('❌ [DEBUG] Toggle show at end only failed:', error);
      console.error('   - Error details:', JSON.stringify(error, null, 2));
      this.snackBar.open('⚠️ Failed to update setting', 'Close', { duration: 3000 });
    }
  }

  /**
   * Update leaderboard display duration
   */
  async updateLeaderboardDuration(event: Event) {
    const input = event.target as HTMLInputElement;
    const value = parseInt(input.value, 10);
    
    if (value >= 3 && value <= 30) {
      this.leaderboardDisplayDuration.set(value);
      console.log('⏱️ [DEBUG] Leaderboard display duration updated to:', value, 'seconds');
      
      // Send to backend via SignalR using host lobby's own connection
      if (!this.hubConnection || this.connectionStatus() !== 'connected') {
        console.error('[HostLobby] Not connected to session');
        this.snackBar.open('⚠️ Not connected to session', 'Close', { duration: 3000 });
        return;
      }
      
      try {
        await this.hubConnection.invoke('SetLeaderboardDisplayDuration', this.sessionCode(), value);
        console.log(`[HostLobby] ✅ Leaderboard timer synced to backend: ${value}s`);
        this.snackBar.open(`⏱️ Display duration set to ${value} seconds`, 'Close', { duration: 2000 });
      } catch (error) {
        console.error('[HostLobby] Failed to sync leaderboard timer:', error);
        this.snackBar.open('⚠️ Failed to update leaderboard timer', 'Close', { duration: 3000 });
      }
    } else {
      console.warn('⚠️ [DEBUG] Invalid duration:', value);
      input.value = this.leaderboardDisplayDuration().toString();
    }
  }

  // ==================== NEW: INTERACTIVE-STYLE LEADERBOARD METHODS ====================
  
  /**
   * Toggle Dynamic Top-N Leaderboard Mode
   */
  toggleTopNLeaderboard() {
    const newState = !this.showTopNLeaderboard();
    this.showTopNLeaderboard.set(newState);
    this.selectedLeaderboardMode.set(newState ? 'dynamic' : null);
    console.log('[HostLobby] Top-N Leaderboard mode:', newState ? 'ENABLED' : 'DISABLED');
    
    if (newState) {
      // Disable other modes
      this.showPodiumLeaderboard.set(false);
      this.showProgressiveLeaderboard.set(false);
      this.showCategoryLeaderboard.set(false);
      
      this.snackBar.open('✅ Dynamic Top-N Leaderboard Enabled', 'Close', { duration: 2000 });
    } else {
      this.snackBar.open('🔒 Dynamic Leaderboard Disabled', 'Close', { duration: 2000 });
    }
  }

  /**
   * Toggle Podium Leaderboard Mode (Final Top 3)
   */
  togglePodiumLeaderboard() {
    const newState = !this.showPodiumLeaderboard();
    this.showPodiumLeaderboard.set(newState);
    this.selectedLeaderboardMode.set(newState ? 'podium' : null);
    console.log('[HostLobby] Podium Leaderboard mode:', newState ? 'ENABLED' : 'DISABLED');
    
    if (newState) {
      // Disable other modes
      this.showTopNLeaderboard.set(false);
      this.showProgressiveLeaderboard.set(false);
      this.showCategoryLeaderboard.set(false);
      
      this.snackBar.open('🏆 Podium Leaderboard Enabled (Shows at End)', 'Close', { duration: 2000 });
    } else {
      this.snackBar.open('🔒 Podium Leaderboard Disabled', 'Close', { duration: 2000 });
    }
  }

  /**
   * Toggle Progressive Leaderboard Mode (Cumulative + Streaks)
   */
  toggleProgressiveLeaderboard() {
    const newState = !this.showProgressiveLeaderboard();
    this.showProgressiveLeaderboard.set(newState);
    this.selectedLeaderboardMode.set(newState ? 'progressive' : null);
    console.log('[HostLobby] Progressive Leaderboard mode:', newState ? 'ENABLED' : 'DISABLED');
    
    if (newState) {
      // Disable other modes
      this.showTopNLeaderboard.set(false);
      this.showPodiumLeaderboard.set(false);
      this.showCategoryLeaderboard.set(false);
      
      this.snackBar.open('🔥 Progressive Leaderboard Enabled (Shows Streaks)', 'Close', { duration: 2000 });
    } else {
      this.snackBar.open('🔒 Progressive Leaderboard Disabled', 'Close', { duration: 2000 });
    }
  }

  /**
   * Toggle Category-Based Leaderboard Mode (Champions by Category)
   */
  toggleCategoryLeaderboard() {
    const newState = !this.showCategoryLeaderboard();
    this.showCategoryLeaderboard.set(newState);
    this.selectedLeaderboardMode.set(newState ? 'category' : null);
    console.log('[HostLobby] Category Leaderboard mode:', newState ? 'ENABLED' : 'DISABLED');
    
    if (newState) {
      // Disable other modes
      this.showTopNLeaderboard.set(false);
      this.showPodiumLeaderboard.set(false);
      this.showProgressiveLeaderboard.set(false);
      
      this.snackBar.open('📊 Category Leaderboard Enabled (Shows Champions)', 'Close', { duration: 2000 });
    } else {
      this.snackBar.open('🔒 Category Leaderboard Disabled', 'Close', { duration: 2000 });
    }
  }

  /**
   * Toggle Option Bar Graph (Auto-display after each question)
   */
  toggleOptionBarGraph() {
    const newState = !this.showOptionBarGraph();
    this.showOptionBarGraph.set(newState);
    console.log('[HostLobby] Option Bar Graph mode:', newState ? 'ENABLED' : 'DISABLED');
    
    if (newState) {
      this.snackBar.open('📊 Option Bar Graph Enabled (Auto-shows after questions)', 'Close', { duration: 2000 });
    } else {
      this.snackBar.open('🔒 Option Bar Graph Disabled', 'Close', { duration: 2000 });
    }
  }

  /**
   * Check if question timer is currently active
   */
  isTimerActive(): boolean {
    const timer = this.questionTimer();
    return this.quizStarted() && !this.quizEnded() && timer.remainingSeconds > 0 && timer.totalSeconds > 0;
  }

  /**
   * View leaderboard for host (Host view only - does NOT broadcast to participants)
   * Toggles control automatic broadcasting to participants
   */
  async viewInteractiveLeaderboard() {
    const mode = this.selectedLeaderboardMode();
    const sessionId = this.sessionId();
    const questionId = this.currentQuestionId();
    
    if (!sessionId) {
      this.snackBar.open('⚠️ No session ID available', 'Close', { duration: 3000 });
      return;
    }

    try {
      console.log('[HostLobby] View Leaderboard clicked (HOST VIEW ONLY) - Mode:', mode, 'SessionId:', sessionId);
      
      // If no specific mode selected, show default full leaderboard (podium style)
      if (!mode) {
        console.log('[HostLobby] No specific mode selected, showing default full leaderboard for host');
        this.isLoadingLeaderboard.set(true);
        
        // Fetch full leaderboard data for HOST VIEW
        const leaderboard = await this.leaderboardService.getLeaderboard(sessionId).toPromise();
        console.log('[HostLobby] Full leaderboard data loaded for host:', leaderboard);
        
        // Show to host in overlay (NO BROADCAST)
        this.leaderboardData.set(leaderboard);
        this.showLeaderboardOverlay.set(true);
        this.isLoadingLeaderboard.set(false);
        
        return;
      }
      
      // If option bar graph is enabled, show option bar graph for host
      if (this.showOptionBarGraph() && questionId) {
        console.log(`[HostLobby] Showing option bar graph overlay for host (question: ${questionId})`);
        
        // Fetch option counts data for HOST VIEW
        const optionData = await this.http.get(`${environment.apiUrl}/Host/Leaderboard/option-counts/${sessionId}/${questionId}`).toPromise();
        
        this.interactiveOverlayData.set(optionData);
        this.interactiveOverlayType.set('option-bar');
        this.showInteractiveOverlay.set(true);
        
        return;
      }

      // Load appropriate leaderboard data based on selected mode for HOST VIEW
      console.log(`[HostLobby] Showing ${mode} leaderboard overlay for host`);
      this.isLoadingLeaderboard.set(true);
      
      let data: any = null;
      
      switch (mode) {
        case 'dynamic':
          data = await this.http.get(`${environment.apiUrl}/Host/Leaderboard/top-n/${sessionId}/10`).toPromise();
          this.interactiveOverlayType.set('topn');
          break;
          
        case 'podium':
          data = await this.http.get(`${environment.apiUrl}/Host/Leaderboard/podium/${sessionId}`).toPromise();
          this.interactiveOverlayType.set('podium');
          break;
          
        case 'progressive':
          data = await this.http.get(`${environment.apiUrl}/Host/Leaderboard/progressive/${sessionId}`).toPromise();
          this.interactiveOverlayType.set('progressive');
          break;
          
        case 'category':
          data = await this.http.get(`${environment.apiUrl}/Host/Leaderboard/category/${sessionId}`).toPromise();
          this.interactiveOverlayType.set('category');
          break;
      }
      
      this.interactiveOverlayData.set(data);
      this.showInteractiveOverlay.set(true);
      this.isLoadingLeaderboard.set(false);
      
      console.log('[HostLobby] ✅ Interactive leaderboard displayed for HOST (not broadcast to participants)');
      
    } catch (error) {
      console.error('[HostLobby] Failed to load leaderboard:', error);
      this.snackBar.open('⚠️ Failed to load leaderboard', 'Close', { duration: 3000 });
      this.isLoadingLeaderboard.set(false);
    }
  }

  /**
   * Close Interactive overlay
   */
  closeInteractiveOverlay() {
    this.showInteractiveOverlay.set(false);
    this.interactiveOverlayType.set(null);
    this.interactiveOverlayData.set(null);
  }

  // ==================== END NEW METHODS ====================

  /**
   * Load participant details with scores and submission status using Leaderboard API
   */
  async loadParticipantDetails() {
    const sessId = this.sessionId();
    if (!sessId) {
      console.warn('[HostLobby] Cannot load participant details - no session ID');
      return;
    }

    try {
      console.log('[HostLobby] Requesting participant details for session ID:', sessId);
      
      // Use the leaderboard API to get live participant data
      const leaderboard = await this.leaderboardService.getLeaderboard(sessId).toPromise();
      
      if (leaderboard && leaderboard.rankings) {
        console.log('[HostLobby] Leaderboard data received:', leaderboard);
        
        // Map leaderboard data to participant details format
        const participants: ParticipantDetail[] = leaderboard.rankings.map((entry: any) => ({
          participantId: entry.participantId || 0,
          nickname: entry.participantName || 'Unknown',
          totalScore: entry.score || 0,
          hasSubmittedCurrentQuestion: entry.hasSubmittedCurrentQuestion || false,
          totalAnswered: entry.totalAnswered || 0,
          correctAnswers: entry.correctAnswers || 0,
          joinedAt: entry.joinedAt
        }));
        
        this.participantList.set(participants);
        console.log('[HostLobby] Participant list updated, count:', participants.length);
      }
    } catch (error) {
      console.error('[HostLobby] Failed to load participant details:', error);
    }
  }

  /**
   * Manually end the quiz
   */
  async manualEndQuiz(skipConfirmation: boolean = false) {
    // Prevent multiple executions
    if (this.isEndingQuiz) {
      console.log('[HostLobby] Quiz already ending, skipping duplicate call');
      return;
    }
    
    this.isEndingQuiz = true;
    
    if (!skipConfirmation) {
      const confirmed = confirm('⚠️ Are you sure you want to end this quiz? This action cannot be undone.');
      if (!confirmed) {
        this.isEndingQuiz = false;
        return;
      }
    }

    try {
      // Stop any running timers FIRST to prevent re-triggering
      if (this.questionTimerInterval) {
        clearInterval(this.questionTimerInterval);
        this.questionTimerInterval = null;
        console.log('[HostLobby] Timer interval cleared');
      }
      
      // Always set local state
      this.quizEnded.set(true);
      
      // Show leaderboard at end if setting is enabled
      if (this.showLeaderboardAtEndOnly() && this.hubConnection && this.connectionStatus() === 'connected') {
        try {
          await this.hubConnection.invoke('ShowLeaderboardAtEnd', this.sessionCode());
          console.log('[HostLobby] Showing leaderboard at quiz end');
        } catch (error) {
          console.error('[HostLobby] Failed to show leaderboard at end:', error);
        }
      }
      
      // ==================== NEW: BROADCAST PODIUM AT QUIZ END ====================
      
      // Broadcast Podium if enabled
      if (this.showPodiumLeaderboard() && this.hubConnection && this.connectionStatus() === 'connected') {
        try {
          console.log('[HostLobby] 🏆 Broadcasting Podium Leaderboard...');
          await this.hubConnection.invoke('BroadcastPodium', this.sessionId());
          console.log('[HostLobby] ✅ Podium broadcast successful');
        } catch (error) {
          console.error('[HostLobby] Failed to broadcast podium:', error);
        }
      }
      
      // ==================== END NEW ====================
      
      // Check connection and try to notify backend
      if (this.hubConnection && this.connectionStatus() === 'connected') {
        await this.hubConnection.invoke('ManualEnd', this.sessionCode());
        console.log('[HostLobby] Successfully sent ManualEnd to backend');
      } else {
        console.warn('[HostLobby] Not connected to SignalR, ending quiz locally only');
        // Still end the quiz locally even if SignalR is disconnected
        if (!skipConfirmation) {
          this.snackBar.open('⚠️ Connection lost, ending quiz locally', 'Close', { duration: 3000 });
        }
      }
      
      // Show brief success message and navigate immediately
      this.snackBar.open('✅ Quiz ended - Redirecting...', 'Close', { duration: 1500 });
      
      // Navigate to results immediately
      setTimeout(() => {
        this.router.navigate(['/results-analysis'], {
          queryParams: { sessionCode: this.sessionCode() }
        });
      }, 500); // Short delay to allow snackbar to show
    } catch (error) {
      console.error('[HostLobby] Manual end failed:', error);
      
      // Even if backend call fails, still end quiz locally for host
      this.quizEnded.set(true);
      
      if (skipConfirmation) {
        // Auto-end from timer - still navigate to results
        this.snackBar.open('⚠️ Quiz ended - Redirecting...', 'Close', { duration: 1500 });
        setTimeout(() => {
          this.router.navigate(['/results-analysis'], {
            queryParams: { sessionCode: this.sessionCode() }
          });
        }, 500);
      } else {
        // Manual end - show error
        this.snackBar.open('⚠️ Failed to end quiz on server', 'Close', { duration: 3000 });
      }
    }
  }

  /**
   * Start periodic session status polling to detect completion
   */
  private statusPollingInterval: any = null;
  
  private startSessionStatusPolling() {
    // Clear any existing interval
    if (this.statusPollingInterval) {
      clearInterval(this.statusPollingInterval);
    }
    
    // Poll every 3 seconds
    this.statusPollingInterval = setInterval(async () => {
      try {
        const response = await fetch(`http://localhost:5195/api/Host/QuizSession/by-code/${this.sessionCode()}`);
        if (response.ok) {
          const session = await response.json();
          
          // Check if session status changed to Completed
          if (session.status === 'Completed' && !this.quizEnded()) {
            console.log('[HostLobby] 🔍 Detected session completion via polling');
            this.quizEnded.set(true);
            this.quizStarted.set(false);
            
            // Stop timers
            if (this.countdownInterval) {
              clearInterval(this.countdownInterval);
              this.countdownInterval = null;
            }
            if (this.questionTimerInterval) {
              clearInterval(this.questionTimerInterval);
              this.questionTimerInterval = null;
            }
            
            // Stop polling since quiz is completed
            if (this.statusPollingInterval) {
              clearInterval(this.statusPollingInterval);
              this.statusPollingInterval = null;
            }
            
            this.snackBar.open('🏁 Quiz completed!', 'Close', { duration: 3000 });
            
            // Navigate to results after a short delay
            setTimeout(() => {
              this.router.navigate(['/results-analysis'], {
                queryParams: { sessionCode: this.sessionCode() }
              });
            }, 1000);
          }
        }
      } catch (error) {
        console.error('[HostLobby] Error polling session status:', error);
      }
    }, 3000);
  }

  /**
   * ✅ Bug #3: Start periodic participant refresh to sync activity counts
   */
  private startParticipantRefresh() {
    // Clear any existing interval
    if (this.participantRefreshInterval) {
      clearInterval(this.participantRefreshInterval);
    }
    
    console.log('[HostLobby] ✅ Starting participant activity refresh (every 2 seconds)');
    
    // Refresh participant list every 2 seconds to show real-time activity
    this.participantRefreshInterval = setInterval(async () => {
      if (this.hubConnection && this.connectionStatus() === 'connected' && !this.quizEnded()) {
        await this.loadParticipantDetails();
      }
    }, 2000);
  }

  /**
   * Disconnect from SignalR
   */
  private async disconnectSignalR() {
    // Stop status polling
    if (this.statusPollingInterval) {
      clearInterval(this.statusPollingInterval);
      this.statusPollingInterval = null;
    }
    
    // ✅ Bug #3: Stop participant refresh polling
    if (this.participantRefreshInterval) {
      clearInterval(this.participantRefreshInterval);
      this.participantRefreshInterval = null;
    }
    
    if (this.hubConnection) {
      try {
        // Notify backend that host is leaving
        await this.hubConnection.invoke('LeaveHostSession', this.sessionCode());
        await this.hubConnection.stop();
        console.log('[HostLobby] SignalR disconnected - Session will switch to AUTO mode');
      } catch (error) {
        console.error('[HostLobby] Error disconnecting:', error);
      }
    }
  }
}
