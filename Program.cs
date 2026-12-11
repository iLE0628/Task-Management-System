using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Business_Task_Management_System
{
    public class Account
    {
        public string Username
        {
            get;
            set;
        }
        public string Password
        {
            get;
            set;
        }
        public string Hierarchy // "Admin (Program Developer)", "Manager", or "Employee"
        {
            get;
            set;
        }
        public DateTime? TimeIn
        {
            get;
            set;
        }
        public DateTime? TimeOut
        {
            get;
            set;
        }

        public Account(string username, string password, string hierarchy)
        {
            Username = username;
            Password = password;
            Hierarchy = hierarchy;
        }
    }

    public abstract class Task
    {
        public int Id
        {
            get;
            set;
        }
        public string AssignedEmployee
        {
            get;
            set;
        }
        public string Title
        {
            get;
            set;
        }
        public string Description
        {
            get;
            set;
        }
        public string Priority // High, Medium, or Low
        {
            get;
            set;
        }
        public string Status // Pending, Ongoing, or Done
        {
            get;
            set;
        }
        public string Deadline
        {
            get;
            set;
        }

        protected Task(int id, string assignedEmployee, string title, string description, string priority, string deadline = "Unscheduled")
        {
            Id = id;
            AssignedEmployee = assignedEmployee;
            Title = title;
            Description = description;
            Priority = priority;
            Status = "Pending"; // Default status
            Deadline = deadline;
        }
    }

    public class WorkTask : Task
    {
        public WorkTask(int id, string assignedEmployee, string title, string description, string priority, string deadline = "Unscheduled")
            : base(id, assignedEmployee, title, description, priority, deadline)
        {
        }
    }

    public class WeeklyScheduleItem
    {
        public string Day
        {
            get;
            set;
        }
        public string EmployeeUsername
        {
            get;
            set;
        }
        public string ShiftOrTask
        {
            get;
            set;
        }
        public int LinkedTaskId
        {
            get;
            set;
        }

        public WeeklyScheduleItem(string day, string employeeUsername, string shiftOrTask, int linkedTaskId = 0)
        {
            Day = day;
            EmployeeUsername = employeeUsername;
            ShiftOrTask = shiftOrTask;
            LinkedTaskId = linkedTaskId;
        }
    }

    public class TaskManager
    {
        private static readonly string[] DaysOfWeek =
        {
            "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"
        };

        private List<Task> tasks = new List<Task>();
        private List<Account> accounts = new List<Account>();
        private List<WeeklyScheduleItem> weeklySchedule = new List<WeeklyScheduleItem>();
        private List<string> logs = new List<string>();
        private Account loginuser = null;
        private string currentWeekLabel = DateTime.Today.ToString("yyyy-MM-dd");
        private int nextId = 1;

        private readonly string tasksfilePath = "tasks.txt";
        private readonly string logsfilePath = "logs.txt";
        private readonly string accountsfilePath = "accounts.txt";
        private readonly string schedulefilePath = "schedule.txt";

        public TaskManager()
        {
            Console.OutputEncoding = Encoding.UTF8;
            LoadAccountsFromFile();
            LoadTasksFromFile();
            LoadScheduleFromFile();
        }

        public bool IsAdmin()
        {
            return loginuser != null && loginuser.Hierarchy == "Admin (Program Developer)";
        }

        public bool IsManager()
        {
            return loginuser != null && loginuser.Hierarchy == "Manager";
        }

        public bool IsEmployee()
        {
            return loginuser != null && loginuser.Hierarchy.Equals("Employee", StringComparison.OrdinalIgnoreCase);
        }

        public bool CanManageTasksAndSchedule()
        {
            return IsAdmin() || IsManager();
        }

        public bool CanDeleteTasks()
        {
            return IsAdmin() || IsManager();
        }

        public bool CanViewAuditLogs()
        {
            return IsAdmin() || IsManager();
        }

        public string GetCurrentRole()
        {
            return loginuser?.Hierarchy ?? "Employee";
        }

        private void WriteColored(string text, ConsoleColor color)
        {
            Console.ForegroundColor = color;
            Console.Write(text);
            Console.ResetColor();
        }

        private void WriteColoredLine(string text, ConsoleColor color)
        {
            Console.ForegroundColor = color;
            Console.WriteLine(text);
            Console.ResetColor();
        }

        private string FormatTableCell(string value, int maxWidth)
        {
            string safeValue = (value ?? "")
                .Replace("\r", " ")
                .Replace("\n", " ")
                .Trim();

            if (maxWidth <= 0) return "";
            if (safeValue.Length <= maxWidth) return safeValue;
            if (maxWidth <= 3) return safeValue.Substring(0, maxWidth);
            return safeValue.Substring(0, maxWidth - 3) + "...";
        }

        private string BuildTaskRowPrefix(Task task)
        {
            return string.Format("{0,-4} | {1,-20} | {2,-20} | {3,-26} | {4,-20} | {5,-8} | ",
                FormatTableCell(task.Id.ToString(), 4),
                FormatTableCell(task.AssignedEmployee, 20),
                FormatTableCell(task.Title, 20),
                FormatTableCell(task.Description, 26),
                FormatTableCell(task.Deadline, 20),
                FormatTableCell(task.Priority, 8));
        }

        private string BuildTaskHeaderLine()
        {
            return string.Format("{0,-4} | {1,-20} | {2,-20} | {3,-26} | {4,-20} | {5,-8} | {6,-9}",
                "ID", "Assigned Username", "Title", "Description", "Deadline", "Priority", "Status");
        }

        private bool IsValidFirstLastUsername(string username)
        {
            if (string.IsNullOrWhiteSpace(username) || username.Any(char.IsWhiteSpace))
                return false;

            string[] parts = username.Split('.');
            return parts.Length == 2
                && !string.IsNullOrWhiteSpace(parts[0])
                && !string.IsNullOrWhiteSpace(parts[1]);
        }

        private bool IsAssignedToCurrentUser(Task task)
        {
            if (task == null || loginuser == null || string.IsNullOrWhiteSpace(task.AssignedEmployee))
                return false;

            return task.AssignedEmployee.Trim().Equals(loginuser.Username.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private IEnumerable<Task> GetEmployeeTasksForMonitoring()
        {
            HashSet<string> employeeUsernames = accounts
                .Where(a => a.Hierarchy.Equals("Employee", StringComparison.OrdinalIgnoreCase))
                .Select(a => a.Username.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            return tasks.Where(t =>
                !string.IsNullOrWhiteSpace(t.AssignedEmployee) &&
                employeeUsernames.Contains(t.AssignedEmployee.Trim()));
        }

        private IEnumerable<Task> GetVisibleTasks()
        {
            if (IsEmployee())
            {
                return tasks.Where(IsAssignedToCurrentUser);
            }
            if (IsManager())
            {
                return GetEmployeeTasksForMonitoring().Concat(tasks.Where(IsAssignedToCurrentUser)).Distinct();
            }
            return tasks;
        }

        private bool TrySelectManagerScope(string actionTitle, out IEnumerable<Task> scopedPool, out string scopeLabel)
        {
            scopedPool = GetVisibleTasks();
            scopeLabel = "All Visible Tasks";

            while (true)
            {
                Console.Clear();
                WriteColoredLine($"===== {actionTitle} (MANAGER SCOPE) =====", ConsoleColor.Cyan);
                Console.WriteLine("1. Employee Tasks (Team Monitoring)");
                Console.WriteLine("2. My Personal Tasks");
                Console.WriteLine("3. All Visible Tasks (Employee + Personal)");
                Console.WriteLine("0. Cancel");
                Console.Write("Choose scope (0-3): ");
                string scopeChoice = Console.ReadLine()?.Trim() ?? "";

                if (scopeChoice == "0")
                {
                    Console.Clear();
                    return false;
                }
                else if (scopeChoice == "1")
                {
                    scopedPool = GetEmployeeTasksForMonitoring();
                    scopeLabel = "Employee Tasks";
                    return true;
                }
                else if (scopeChoice == "2")
                {
                    scopedPool = tasks.Where(IsAssignedToCurrentUser);
                    scopeLabel = "My Personal Tasks";
                    return true;
                }
                else if (scopeChoice == "3")
                {
                    scopedPool = GetVisibleTasks();
                    scopeLabel = "All Visible Tasks";
                    return true;
                }
                else
                {
                    WriteColoredLine("\nInvalid choice! Enter 0, 1, 2, or 3.\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                }
            }
        }

        private string ReadPasswordWithAsterisks()
        {
            string password = "";
            while (true)
            {
                ConsoleKeyInfo keyInfo = Console.ReadKey(intercept: true);

                if (keyInfo.Key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    break;
                }
                else if (keyInfo.Key == ConsoleKey.Backspace)
                {
                    if (password.Length > 0)
                    {
                        password = password.Substring(0, password.Length - 1);
                        Console.Write("\b \b");
                    }
                }
                else if (!char.IsControl(keyInfo.KeyChar))
                {
                    password += keyInfo.KeyChar;
                    WriteColored("*", ConsoleColor.Yellow);
                }
            }
            return password.Trim();
        }

        private void LoadAccountsFromFile()
        {
            if (File.Exists(accountsfilePath))
            {
                string[] lines = File.ReadAllLines(accountsfilePath);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] parts = line.Split('|');
                    if (parts.Length == 3)
                    {
                        string role = parts[2].Trim();
                        if (role == "Guest") role = "Employee";
                        accounts.Add(new Account(parts[0].Trim(), parts[1].Trim(), role));
                    }
                }
            }

            if (accounts.Count == 0)
            {
                accounts.Add(new Account("admin", "admin123", "Admin (Program Developer)"));
                SaveAccountsToFile();
            }
        }

        private void SaveAccountsToFile()
        {
            List<string> lines = new List<string>();
            for (int i = 0; i < accounts.Count; i++)
            {
                Account acc = accounts[i];
                lines.Add($"{acc.Username} | {acc.Password} | {acc.Hierarchy}");
            }
            File.WriteAllLines(accountsfilePath, lines);
        }

        public bool RegisterUser()
        {
            while (true)
            {
                Console.Clear();
                WriteColoredLine("===== EMPLOYEE REGISTRATION =====", ConsoleColor.Cyan);
                WriteColoredLine("Username format required: firstname.lastname (e.g., juan.delacruz)", ConsoleColor.Yellow);
                Console.Write("Enter New Username (or 0 to cancel): ");
                string username = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();

                if (username == "0")
                {
                    Console.Clear();
                    return false;
                }

                if (string.IsNullOrEmpty(username))
                {
                    WriteColoredLine("Username cannot be empty!\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                if (!IsValidFirstLastUsername(username))
                {
                    WriteColoredLine("Invalid username format! Use 'firstname.lastname' with no spaces (e.g., juan.delacruz).\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                Account existing = accounts.Find(a => a.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    WriteColoredLine("Username already taken! Please choose another.\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                Console.Write("Enter Password: ");
                string password = ReadPasswordWithAsterisks();

                Console.Write("Confirm Password: ");
                string confirmPassword = ReadPasswordWithAsterisks();

                if (string.IsNullOrEmpty(password))
                {
                    WriteColoredLine("Password cannot be empty!\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                if (password != confirmPassword)
                {
                    WriteColoredLine("Passwords do not match! Please try again.\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                string hierarchy = "Employee";

                accounts.Add(new Account(username, password, hierarchy));
                SaveAccountsToFile();

                LogAction($"New account registered for '{username}' with role [Employee].");
                WriteColoredLine($"\nRegistration successful! Your account is set to [Employee]. Contact Admin if you need promotion to Manager.\n", ConsoleColor.Green);
                return true;
            }
        }

        public bool LoginUser()
        {
            while (true)
            {
                Console.Clear();
                WriteColoredLine("===== SYSTEM LOGIN =====", ConsoleColor.Cyan);
                Console.Write("Username (or 0 to cancel): ");
                string username = Console.ReadLine()?.Trim() ?? "";

                if (username == "0")
                {
                    Console.Clear();
                    return false;
                }

                Console.Write("Password: ");
                string password = ReadPasswordWithAsterisks();
                Account found = accounts.Find(a => a.Username.Equals(username, StringComparison.OrdinalIgnoreCase) && a.Password == password);

                if (found != null)
                {
                    loginuser = found;
                    loginuser.TimeIn = DateTime.Now;
                    LogAction($"User '{loginuser.Username}' logged in as [{loginuser.Hierarchy}].");
                    WriteColoredLine($"Login Successful! Welcome, {loginuser.Username} [{loginuser.Hierarchy}]!\n", ConsoleColor.Green);
                    return true;
                }
                else
                {
                    WriteColoredLine("Incorrect username or password! Please try again.\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                }
            }
        }

        public void LogoutUser()
        {
            if (loginuser != null)
            {
                loginuser.TimeOut = DateTime.Now;
                LogAction($"User '{loginuser.Username}' logged out from [{loginuser.Hierarchy}].");
                loginuser = null;
            }
        }

        private void LogAction(string actionDesc)
        {
            string logEntry = $"[{DateTime.Now}] {actionDesc}";
            logs.Add(logEntry);
            File.AppendAllText(logsfilePath, logEntry + Environment.NewLine);
        }

        public void ViewAuditLogs()
        {
            if (!CanViewAuditLogs())
            {
                WriteColoredLine("\n[ACCESS DENIED] Only Manager or Admin (Program Developer) can view audit logs.\n", ConsoleColor.Red);
                return;
            }

            WriteColoredLine("===== SYSTEM AUDIT LOGS =====", ConsoleColor.Cyan);
            if (File.Exists(logsfilePath))
            {
                string[] logLines = File.ReadAllLines(logsfilePath);
                if (logLines.Length == 0)
                {
                    WriteColoredLine("No audit logs recorded yet.", ConsoleColor.Yellow);
                }
                else
                {
                    for (int i = 0; i < logLines.Length; i++)
                    {
                        Console.WriteLine(logLines[i]);
                    }
                }
            }
            else
            {
                WriteColoredLine("No audit log file found yet.", ConsoleColor.Yellow);
            }
            WriteColoredLine("=============================", ConsoleColor.Cyan);
        }

        public void ViewAccounts()
        {
            if (!IsAdmin())
            {
                WriteColoredLine("\n[ACCESS DENIED] Only Admin (Program Developer) can view user accounts.\n", ConsoleColor.Red);
                return;
            }

            WriteColoredLine("========================================================", ConsoleColor.Cyan);
            WriteColoredLine(string.Format("{0,-24} | {1,-28}", "Username", "Role / Hierarchy"), ConsoleColor.Cyan);
            WriteColoredLine("========================================================", ConsoleColor.Cyan);
            for (int i = 0; i < accounts.Count; i++)
            {
                Account acc = accounts[i];
                Console.WriteLine(string.Format("{0,-24} | {1,-28}", acc.Username, acc.Hierarchy));
            }
            WriteColoredLine("========================================================\n", ConsoleColor.Cyan);
        }

        public bool ChangeUserRole()
        {
            if (!IsAdmin())
            {
                WriteColoredLine("\n[ACCESS DENIED] Only Admin (Program Developer) can promote or change user roles.\n", ConsoleColor.Red);
                return false;
            }

            while (true)
            {
                Console.Clear();
                WriteColoredLine("===== PROMOTE / MANAGE USER ROLES (ADMIN ONLY) =====", ConsoleColor.Cyan);
                WriteColoredLine("========================================================", ConsoleColor.Cyan);
                WriteColoredLine(string.Format("{0,-24} | {1,-28}", "Username", "Current Role"), ConsoleColor.Cyan);
                WriteColoredLine("========================================================", ConsoleColor.Cyan);
                for (int i = 0; i < accounts.Count; i++)
                {
                    Account acc = accounts[i];
                    Console.WriteLine(string.Format("{0,-24} | {1,-28}", acc.Username, acc.Hierarchy));
                }
                WriteColoredLine("========================================================\n", ConsoleColor.Cyan);

                Console.Write("Enter Username to promote/change role (or 0 to cancel): ");
                string targetUsername = Console.ReadLine()?.Trim() ?? "";

                if (targetUsername == "0")
                {
                    Console.Clear();
                    return false;
                }

                if (string.IsNullOrEmpty(targetUsername))
                {
                    WriteColoredLine("Username cannot be empty!\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                Account target = accounts.Find(a => a.Username.Equals(targetUsername, StringComparison.OrdinalIgnoreCase));
                if (target == null)
                {
                    WriteColoredLine($"Account '{targetUsername}' not found!\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                if (target.Hierarchy == "Admin (Program Developer)")
                {
                    WriteColoredLine("Admin (Program Developer) accounts cannot be modified here.\n", ConsoleColor.Yellow);
                    Program.PauseAndClear();
                    continue;
                }

                while (true)
                {
                    Console.WriteLine($"\nSelected Account: {target.Username} [Current Role: {target.Hierarchy}]");
                    Console.WriteLine("1. Employee");
                    Console.WriteLine("2. Manager (Promote)");
                    Console.WriteLine("0. Cancel");
                    Console.Write("Choose role (1-2): ");
                    string roleChoice = Console.ReadLine()?.Trim() ?? "";

                    if (roleChoice == "0")
                    {
                        Console.Clear();
                        return false;
                    }
                    else if (roleChoice == "1")
                    {
                        target.Hierarchy = "Employee";
                        break;
                    }
                    else if (roleChoice == "2")
                    {
                        target.Hierarchy = "Manager";
                        break;
                    }
                    else
                    {
                        WriteColoredLine("Invalid choice! Enter 1, 2, or 0.\n", ConsoleColor.Red);
                    }
                }

                SaveAccountsToFile();
                LogAction($"Admin '{loginuser.Username}' set '{target.Username}' role to [{target.Hierarchy}].");
                WriteColoredLine($"\nSuccess! '{target.Username}' is now [{target.Hierarchy}].\n", ConsoleColor.Green);
                return true;
            }
        }

        private void LoadScheduleFromFile()
        {
            weeklySchedule.Clear();
            currentWeekLabel = DateTime.Today.ToString("yyyy-MM-dd");

            if (File.Exists(schedulefilePath))
            {
                string[] lines = File.ReadAllLines(schedulefilePath);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    if (line.StartsWith("WEEK", StringComparison.OrdinalIgnoreCase))
                    {
                        string[] meta = line.Split('|');
                        if (meta.Length == 2 && !string.IsNullOrWhiteSpace(meta[1]))
                        {
                            currentWeekLabel = meta[1].Trim();
                        }
                        continue;
                    }

                    // Format: Day | EmployeeUsername | ShiftOrTask | LinkedTaskId (optional)
                    string[] parts = line.Split('|');
                    if (parts.Length >= 3)
                    {
                        int linkedId = 0;
                        if (parts.Length >= 4)
                        {
                            int.TryParse(parts[3].Trim(), out linkedId);
                        }

                        weeklySchedule.Add(new WeeklyScheduleItem(
                            parts[0].Trim(),
                            parts[1].Trim(),
                            parts[2].Trim(),
                            linkedId
                        ));
                    }
                }
            }
        }

        private void SaveScheduleToFile()
        {
            List<string> lines = new List<string>
            {
                $"WEEK | {currentWeekLabel}"
            };

            for (int i = 0; i < weeklySchedule.Count; i++)
            {
                WeeklyScheduleItem item = weeklySchedule[i];
                lines.Add($"{item.Day} | {item.EmployeeUsername} | {item.ShiftOrTask} | {item.LinkedTaskId}");
            }

            File.WriteAllLines(schedulefilePath, lines);
        }

        private void SyncTaskScheduleEntry(Task task, string deadlineDay)
        {
            weeklySchedule.RemoveAll(s => s.LinkedTaskId == task.Id);

            string summaryText = $"[Task #{task.Id}] {task.Title} (Due: {task.Deadline} | {task.Priority} | {task.Status})";
            weeklySchedule.Add(new WeeklyScheduleItem(deadlineDay, task.AssignedEmployee, summaryText, task.Id));
            SaveScheduleToFile();
        }

        private void RefreshLinkedScheduleItems()
        {
            bool changed = false;
            for (int i = 0; i < weeklySchedule.Count; i++)
            {
                WeeklyScheduleItem item = weeklySchedule[i];
                if (item.LinkedTaskId > 0)
                {
                    Task linkedTask = tasks.Find(t => t.Id == item.LinkedTaskId);
                    if (linkedTask != null)
                    {
                        item.EmployeeUsername = linkedTask.AssignedEmployee;
                        item.ShiftOrTask = $"[Task #{linkedTask.Id}] {linkedTask.Title} (Due: {linkedTask.Deadline} | {linkedTask.Priority} | {linkedTask.Status})";
                        changed = true;
                    }
                }
            }
            if (changed) SaveScheduleToFile();
        }

        public void ViewWeeklySchedule()
        {
            Console.Clear();

            List<WeeklyScheduleItem> visibleEntries = IsEmployee()
                ? weeklySchedule.Where(s => s.EmployeeUsername.Equals(loginuser.Username, StringComparison.OrdinalIgnoreCase)).ToList()
                : weeklySchedule;

            string title = IsEmployee()
                ? $"MY WEEKLY SCHEDULE TABLE [{loginuser.Username}] (Week Starting: {currentWeekLabel})"
                : $"WEEKLY SCHEDULE TABLE (Week Starting: {currentWeekLabel})";

            WriteColoredLine($"===== {title} =====", ConsoleColor.Cyan);
            WriteColoredLine("========================================================================================================", ConsoleColor.Cyan);
            WriteColoredLine(string.Format("{0,-12} | {1,-22} | {2,-60}", "Day", "Employee Username", "Assigned Schedule / Task Deadline"), ConsoleColor.Cyan);
            WriteColoredLine("========================================================================================================", ConsoleColor.Cyan);

            if (visibleEntries.Count == 0)
            {
                WriteColoredLine(IsEmployee()
                    ? "No weekly schedule entries assigned to your account yet."
                    : "No weekly schedule entries set yet.", ConsoleColor.Yellow);
            }
            else
            {
                List<WeeklyScheduleItem> ordered = visibleEntries
                    .OrderBy(s => Array.IndexOf(DaysOfWeek, s.Day) == -1 ? 99 : Array.IndexOf(DaysOfWeek, s.Day))
                    .ToList();

                for (int i = 0; i < ordered.Count; i++)
                {
                    WeeklyScheduleItem item = ordered[i];
                    Console.WriteLine(string.Format("{0,-12} | {1,-22} | {2,-60}",
                        item.Day, item.EmployeeUsername, item.ShiftOrTask));
                }
            }

            WriteColoredLine("========================================================================================================\n", ConsoleColor.Cyan);
        }

        public bool ManageWeeklySchedule()
        {
            if (!CanManageTasksAndSchedule())
            {
                WriteColoredLine("\n[ACCESS DENIED] Only Manager or Admin (Program Developer) can reset the weekly schedule.\n", ConsoleColor.Red);
                return false;
            }

            while (true)
            {
                Console.Clear();
                ViewWeeklySchedule();
                WriteColoredLine("===== WEEKLY SCHEDULE MANAGEMENT (MANAGER / ADMIN) =====", ConsoleColor.Cyan);
                Console.WriteLine("1. Reset Weekly Schedule for Next Week");
                Console.WriteLine("0. Back to Dashboard");
                Console.Write("Choose an option (0-1): ");
                string choice = Console.ReadLine()?.Trim() ?? "";

                if (choice == "0")
                {
                    Console.Clear();
                    return false;
                }
                else if (choice == "1")
                {
                    WriteColored("\nReset current weekly schedule to start a new week? (y/n): ", ConsoleColor.Yellow);
                    string confirm = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();

                    if (confirm == "y" || confirm == "yes")
                    {
                        WriteColoredLine("Blank = Today's Date", ConsoleColor.Yellow);
                        WriteColoredLine("Example: December 14-20", ConsoleColor.Yellow);
                        Console.Write("Enter New Week Start Date / Label: ");
                        string newWeek = Console.ReadLine()?.Trim();
                        currentWeekLabel = string.IsNullOrWhiteSpace(newWeek)
                            ? DateTime.Today.ToString("yyyy-MM-dd")
                            : newWeek;

                        weeklySchedule.Clear();
                        SaveScheduleToFile();
                        LogAction($"{loginuser.Hierarchy} '{loginuser.Username}' reset the weekly schedule for week '{currentWeekLabel}'.");
                        WriteColoredLine($"\nWeekly schedule reset for new week ({currentWeekLabel})!\n", ConsoleColor.Green);
                        return true;
                    }
                    else
                    {
                        WriteColoredLine("\nWeekly schedule reset cancelled.\n", ConsoleColor.Yellow);
                        Program.PauseAndClear();
                    }
                }
                else
                {
                    WriteColoredLine("\nInvalid choice! Enter 0 or 1.\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                }
            }
        }

        private void ReindexTaskIds(int deletedTaskId)
        {
            Dictionary<int, int> idMap = new Dictionary<int, int>();
            for (int i = 0; i < tasks.Count; i++)
            {
                int oldId = tasks[i].Id;
                int newId = i + 1;
                idMap[oldId] = newId;
                tasks[i].Id = newId;
            }
            nextId = tasks.Count + 1;

            weeklySchedule.RemoveAll(s => s.LinkedTaskId == deletedTaskId);
            for (int i = 0; i < weeklySchedule.Count; i++)
            {
                if (weeklySchedule[i].LinkedTaskId > 0 && idMap.TryGetValue(weeklySchedule[i].LinkedTaskId, out int updatedId))
                {
                    weeklySchedule[i].LinkedTaskId = updatedId;
                }
            }
            RefreshLinkedScheduleItems();
            SaveScheduleToFile();
        }

        private void LoadTasksFromFile()
        {
            if (File.Exists(tasksfilePath))
            {
                string[] lines = File.ReadAllLines(tasksfilePath);
                int maxId = 0;

                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    // Format: Id | AssignedEmployee | Title | Description | Priority | Status | Deadline
                    string[] parts = line.Split('|');
                    if (parts.Length >= 6)
                    {
                        if (int.TryParse(parts[0].Trim(), out int id))
                        {
                            string deadline = parts.Length >= 7 ? parts[6].Trim() : "Unscheduled";
                            WorkTask loadedTask = new WorkTask(id, parts[1].Trim(), parts[2].Trim(), parts[3].Trim(), parts[4].Trim(), deadline)
                            {
                                Status = parts[5].Trim()
                            };
                            tasks.Add(loadedTask);

                            if (id > maxId) maxId = id;
                        }
                    }
                }
                nextId = maxId + 1;
            }
        }

        private void SaveTasksToFile()
        {
            List<string> lines = new List<string>();
            for (int i = 0; i < tasks.Count; i++)
            {
                Task t = tasks[i];
                string line = $"{t.Id} | {t.AssignedEmployee} | {t.Title} | {t.Description} | {t.Priority} | {t.Status} | {t.Deadline}";
                lines.Add(line);
            }
            File.WriteAllLines(tasksfilePath, lines);
        }

        public bool AddTask()
        {
            if (!CanManageTasksAndSchedule())
            {
                WriteColoredLine("\n[ACCESS DENIED] Only Manager or Admin (Program Developer) can create and assign tasks.\n", ConsoleColor.Red);
                return false;
            }

            while (true)
            {
                Console.Clear();
                WriteColoredLine("===== ADD NEW TASK (MANAGER / ADMIN) =====", ConsoleColor.Cyan);

                List<Account> assignableUsers = accounts
                    .Where(a => a.Hierarchy.Equals("Employee", StringComparison.OrdinalIgnoreCase)
                             || a.Hierarchy.Equals("Manager", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (assignableUsers.Count > 0)
                {
                    Console.WriteLine("Available Assignable Usernames (Employee / Manager):");
                    for (int i = 0; i < assignableUsers.Count; i++)
                    {
                        Console.WriteLine($"- {assignableUsers[i].Username} [{assignableUsers[i].Hierarchy}]");
                    }
                    Console.WriteLine();
                }

                Console.Write("Which User Would you Like to Assign this Task With? (or 0 to cancel): ");
                string assignedUsername = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();

                if (assignedUsername == "0")
                {
                    Console.Clear();
                    return false;
                }

                if (string.IsNullOrEmpty(assignedUsername))
                {
                    WriteColoredLine("Username cannot be empty!\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                Account targetUser = assignableUsers.FirstOrDefault(a =>
                    a.Username.Equals(assignedUsername, StringComparison.OrdinalIgnoreCase));

                if (targetUser == null)
                {
                    WriteColoredLine($"No assignable Employee or Manager account found with username '{assignedUsername}'!\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                Console.Write("Enter Title of Task: ");
                string title = Console.ReadLine()?.Trim() ?? "";

                if (string.IsNullOrEmpty(title))
                {
                    WriteColoredLine("Task title cannot be empty!\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                Console.Write("Enter Description of Task (optional): ");
                string desc = Console.ReadLine()?.Trim() ?? "";

                Console.Write("Enter Priority (High, Medium, Low[Default]): ");
                string priority = Console.ReadLine()?.Trim();
                if (string.IsNullOrEmpty(priority)) priority = "Low";

                string deadlineDay = "";
                while (true)
                {
                    Console.WriteLine("\nSelect Deadline Day for Weekly Schedule:");
                    for (int i = 0; i < DaysOfWeek.Length; i++)
                    {
                        Console.WriteLine($"{i + 1}. {DaysOfWeek[i]}");
                    }
                    Console.Write("Choose deadline day (1-7, or 0 to cancel): ");
                    string dayInput = Console.ReadLine()?.Trim() ?? "";

                    if (dayInput == "0")
                    {
                        Console.Clear();
                        return false;
                    }

                    if (int.TryParse(dayInput, out int dayIndex) && dayIndex >= 1 && dayIndex <= DaysOfWeek.Length)
                    {
                        deadlineDay = DaysOfWeek[dayIndex - 1];
                        break;
                    }

                    WriteColoredLine("Invalid day selection! Please choose 1-7.\n", ConsoleColor.Red);
                }

                Console.Write("Enter Deadline Time / Date Note (optional, e.g., 5:00 PM): ");
                string deadlineNote = Console.ReadLine()?.Trim() ?? "";
                string fullDeadline = string.IsNullOrWhiteSpace(deadlineNote)
                    ? deadlineDay
                    : $"{deadlineDay} ({deadlineNote})";

                WorkTask newTask = new WorkTask(nextId++, targetUser.Username, title, desc, priority, fullDeadline);
                tasks.Add(newTask);
                SaveTasksToFile();
                SyncTaskScheduleEntry(newTask, deadlineDay);

                LogAction($"{loginuser.Hierarchy} '{loginuser.Username}' added Task #{newTask.Id} ('{title}') assigned to '{targetUser.Username}' with deadline [{fullDeadline}].");
                WriteColoredLine($"\nTask added, linked to '{targetUser.Username}', and posted to the Weekly Schedule ({deadlineDay})! Total Tasks: {tasks.Count}\n", ConsoleColor.Green);
                return true;
            }
        }

        private void RenderTaskTable(List<Task> taskList, string headerTitle, string emptyMessage)
        {
            string headerLine = BuildTaskHeaderLine();
            string border = new string('=', headerLine.Length);

            WriteColoredLine($"===== {headerTitle} =====", ConsoleColor.Cyan);
            WriteColoredLine(border, ConsoleColor.Cyan);
            WriteColoredLine(headerLine, ConsoleColor.Cyan);
            WriteColoredLine(border, ConsoleColor.Cyan);

            if (taskList.Count == 0)
            {
                WriteColoredLine(emptyMessage, ConsoleColor.Yellow);
            }
            else
            {
                for (int i = 0; i < taskList.Count; i++)
                {
                    Task task = taskList[i];
                    ConsoleColor statusColor = task.Status == "Done" ? ConsoleColor.Green :
                                         task.Status == "Ongoing" ? ConsoleColor.Yellow : ConsoleColor.White;
                    WriteColored(BuildTaskRowPrefix(task), ConsoleColor.White);
                    WriteColoredLine(string.Format("{0,-9}", FormatTableCell(task.Status, 9)), statusColor);
                }
            }
            WriteColoredLine(border, ConsoleColor.Cyan);
            Console.WriteLine($"Visible Tasks: {taskList.Count}");
        }

        public void ViewTasks()
        {
            List<Task> visibleTasks = IsManager()
                ? GetEmployeeTasksForMonitoring().ToList()
                : GetVisibleTasks().ToList();

            string headerTitle = IsEmployee()
                ? $"MY ASSIGNED TASKS [{loginuser.Username}]"
                : IsManager()
                    ? "EMPLOYEE TASKS (TEAM MONITORING)"
                    : "ALL SYSTEM TASKS";

            string emptyMessage = IsEmployee()
                ? "No tasks are currently assigned to your account."
                : IsManager()
                    ? "No tasks are currently assigned to Employee accounts."
                    : "No tasks available.";

            RenderTaskTable(visibleTasks, headerTitle, emptyMessage);
        }

        public void ViewMyTasks()
        {
            List<Task> myTasks = tasks.Where(IsAssignedToCurrentUser).ToList();
            RenderTaskTable(
                myTasks,
                $"MY PERSONAL TASKS [{loginuser?.Username ?? "Unknown"}]",
                "No personal tasks are currently assigned to your account."
            );
        }

        public bool SearchTasksByTitle()
        {
            IEnumerable<Task> pool = GetVisibleTasks();
            string scopeLabel = IsEmployee() ? "My Tasks" : "All Tasks";

            if (IsManager())
            {
                if (!TrySelectManagerScope("SEARCH TASKS BY TITLE", out pool, out scopeLabel))
                {
                    return false;
                }
            }

            while (true)
            {
                Console.Clear();
                WriteColoredLine($"===== SEARCH TASKS BY TITLE [{scopeLabel}] =====", ConsoleColor.Cyan);
                Console.Write("Enter Task Title keyword to search (or 0 to cancel): ");
                string query = Console.ReadLine()?.Trim() ?? "";

                if (query == "0")
                {
                    Console.Clear();
                    return false;
                }

                if (string.IsNullOrEmpty(query))
                {
                    WriteColoredLine("Search keyword cannot be empty!\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                List<Task> matches = pool
                    .Where(t => !string.IsNullOrEmpty(t.Title) &&
                                t.Title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();

                string headerLine = BuildTaskHeaderLine();
                string border = new string('=', headerLine.Length);

                Console.Clear();
                WriteColoredLine(border, ConsoleColor.Cyan);
                WriteColoredLine(headerLine, ConsoleColor.Cyan);
                WriteColoredLine(border, ConsoleColor.Cyan);

                if (matches.Count == 0)
                {
                    WriteColoredLine($"No tasks found in [{scopeLabel}] with title matching '{query}'.", ConsoleColor.Yellow);
                }
                else
                {
                    for (int i = 0; i < matches.Count; i++)
                    {
                        Task task = matches[i];
                        Console.WriteLine(BuildTaskRowPrefix(task) + string.Format("{0,-9}", FormatTableCell(task.Status, 9)));
                    }
                }
                WriteColoredLine(border, ConsoleColor.Cyan);

                LogAction($"User '{loginuser?.Username ?? "Unknown"}' searched [{scopeLabel}] by title '{query}' ({matches.Count} result(s)).");
                return true;
            }
        }

        public bool SearchTasksByAssigned()
        {
            if (!CanManageTasksAndSchedule())
            {
                WriteColoredLine("\n[ACCESS DENIED] Only Manager or Admin (Program Developer) can search tasks by assigned name/surname.\n", ConsoleColor.Red);
                return false;
            }

            IEnumerable<Task> pool = GetVisibleTasks();
            string scopeLabel = "All Tasks";

            if (IsManager())
            {
                if (!TrySelectManagerScope("SEARCH TASKS BY ASSIGNED NAME / SURNAME", out pool, out scopeLabel))
                {
                    return false;
                }
            }

            while (true)
            {
                Console.Clear();
                WriteColoredLine($"===== SEARCH TASKS BY ASSIGNED NAME / SURNAME [{scopeLabel}] =====", ConsoleColor.Cyan);
                Console.Write("Enter Assigned Name, Surname, or Username to search (or 0 to cancel): ");
                string query = Console.ReadLine()?.Trim() ?? "";

                if (query == "0")
                {
                    Console.Clear();
                    return false;
                }

                if (string.IsNullOrEmpty(query))
                {
                    WriteColoredLine("Search keyword cannot be empty!\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                List<Task> matches = pool
                    .Where(t => !string.IsNullOrEmpty(t.AssignedEmployee) &&
                                t.AssignedEmployee.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();

                string headerLine = BuildTaskHeaderLine();
                string border = new string('=', headerLine.Length);

                Console.Clear();
                WriteColoredLine(border, ConsoleColor.Cyan);
                WriteColoredLine(headerLine, ConsoleColor.Cyan);
                WriteColoredLine(border, ConsoleColor.Cyan);

                if (matches.Count == 0)
                {
                    WriteColoredLine($"No tasks found in [{scopeLabel}] assigned to '{query}'.", ConsoleColor.Yellow);
                }
                else
                {
                    for (int i = 0; i < matches.Count; i++)
                    {
                        Task task = matches[i];
                        Console.WriteLine(BuildTaskRowPrefix(task) + string.Format("{0,-9}", FormatTableCell(task.Status, 9)));
                    }
                }
                WriteColoredLine(border, ConsoleColor.Cyan);

                LogAction($"User '{loginuser?.Username ?? "Unknown"}' searched [{scopeLabel}] by assigned name/surname '{query}' ({matches.Count} result(s)).");
                return true;
            }
        }

        public bool UpdateTaskStatus()
        {
            List<Task> visibleTasks = GetVisibleTasks().ToList();
            if (visibleTasks.Count == 0)
            {
                WriteColoredLine(IsEmployee() ? "\nNo tasks assigned to your account to update.\n" : "\nNo tasks available to update.\n", ConsoleColor.Yellow);
                return false;
            }

            while (true)
            {
                Console.Clear();
                WriteColoredLine("===== UPDATE TASK STATUS (Pending / Ongoing / Done) =====", ConsoleColor.Cyan);
                Console.Write("Enter Task ID (or 0 to cancel): ");
                string input = Console.ReadLine()?.Trim() ?? "";

                if (input == "0")
                {
                    Console.Clear();
                    return false;
                }

                if (!int.TryParse(input, out int id))
                {
                    WriteColoredLine("Invalid input! Please enter a numeric Task ID.\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                Task task = visibleTasks.Find(t => t.Id == id);
                if (task == null)
                {
                    WriteColoredLine(IsEmployee()
                        ? $"Task ID #{id} is not assigned to your account or does not exist!\n"
                        : $"Task ID #{id} not found! Please try again.\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                while (true)
                {
                    Console.Clear();
                    WriteColoredLine("===== UPDATE TASK STATUS (Pending / Ongoing / Done) =====", ConsoleColor.Cyan);
                    WriteColoredLine("\n--- Task Selected for Status Update ---", ConsoleColor.Yellow);
                    Console.WriteLine($"ID          : {task.Id}");
                    Console.WriteLine($"Assigned To : {task.AssignedEmployee}");
                    Console.WriteLine($"Title       : {task.Title}");
                    Console.WriteLine($"Description : {task.Description}");
                    Console.WriteLine($"Deadline    : {task.Deadline}");
                    Console.WriteLine($"Priority    : {task.Priority}");
                    Console.WriteLine($"Status      : {task.Status}");
                    WriteColoredLine("---------------------------------------", ConsoleColor.Yellow);
                    Console.WriteLine("\nSelect New Status:");
                    Console.WriteLine("1. Pending");
                    Console.WriteLine("2. Ongoing");
                    Console.WriteLine("3. Done");
                    Console.WriteLine("0. Cancel");
                    Console.Write("Choose status (1-3): ");
                    string statusChoice = Console.ReadLine()?.Trim() ?? "";

                    if (statusChoice == "0")
                    {
                        Console.Clear();
                        return false;
                    }
                    else if (statusChoice == "1")
                    {
                        task.Status = "Pending";
                        break;
                    }
                    else if (statusChoice == "2")
                    {
                        task.Status = "Ongoing";
                        break;
                    }
                    else if (statusChoice == "3")
                    {
                        task.Status = "Done";
                        break;
                    }
                    else
                    {
                        WriteColoredLine("\nInvalid choice! Enter 1, 2, 3, or 0.\n", ConsoleColor.Red);
                        Program.PauseAndClear();
                    }
                }

                SaveTasksToFile();
                RefreshLinkedScheduleItems();
                LogAction($"User '{loginuser.Username}' updated Task #{task.Id} status to [{task.Status}].");
                WriteColoredLine($"\nTask #{task.Id} status updated to '{task.Status}'!\n", ConsoleColor.Green);
                return true;
            }
        }

        public bool DeletingTask()
        {
            if (!CanDeleteTasks())
            {
                WriteColoredLine("\n[ACCESS DENIED] Only Manager or Admin (Program Developer) can delete tasks.\n", ConsoleColor.Red);
                return false;
            }

            if (tasks.Count == 0)
            {
                WriteColoredLine("\nNo tasks available to delete.\n", ConsoleColor.Yellow);
                return false;
            }

            int maxId = tasks.Max(t => t.Id);

            while (true)
            {
                Console.Clear();
                WriteColoredLine("===== DELETE A TASK =====", ConsoleColor.Cyan);
                Console.Write($"Enter Task ID to delete [1-{maxId}] (or 0 to cancel): ");
                string input = Console.ReadLine()?.Trim() ?? "";

                if (input == "0")
                {
                    Console.Clear();
                    return false;
                }

                if (!int.TryParse(input, out int id))
                {
                    WriteColoredLine("Invalid ID format! Please enter a valid number.\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                Task task = tasks.Find(t => t.Id == id);
                if (task == null)
                {
                    WriteColoredLine($"Task ID #{id} not found! Please try again.\n", ConsoleColor.Red);
                    Program.PauseAndClear();
                    continue;
                }

                while (true)
                {
                    Console.Clear();
                    WriteColoredLine("===== DELETE A TASK =====", ConsoleColor.Cyan);
                    WriteColoredLine("\n--- Task Selected for Deletion ---", ConsoleColor.Yellow);
                    Console.WriteLine($"ID          : {task.Id}");
                    Console.WriteLine($"Assigned To : {task.AssignedEmployee}");
                    Console.WriteLine($"Title       : {task.Title}");
                    Console.WriteLine($"Description : {task.Description}");
                    Console.WriteLine($"Deadline    : {task.Deadline}");
                    Console.WriteLine($"Priority    : {task.Priority}");
                    Console.WriteLine($"Status      : {task.Status}");
                    WriteColoredLine("----------------------------------", ConsoleColor.Yellow);
                    WriteColored("Are you sure you want to delete this task? (y/n): ", ConsoleColor.Yellow);
                    string confirm = Console.ReadLine()?.Trim().ToLower() ?? "";

                    if (confirm == "y" || confirm == "yes")
                    {
                        int deletedId = task.Id;
                        string deletedTitle = task.Title;

                        tasks.Remove(task);
                        ReindexTaskIds(deletedId);
                        SaveTasksToFile();
                        LogAction($"{loginuser.Hierarchy} '{loginuser.Username}' deleted Task #{deletedId} ('{deletedTitle}') and re-indexed remaining task IDs.");
                        WriteColoredLine($"\nTask #{deletedId} deleted and remaining task IDs updated! Remaining Tasks: {tasks.Count}\n", ConsoleColor.Green);
                        return true;
                    }
                    else if (confirm == "n" || confirm == "no")
                    {
                        WriteColoredLine($"\nTask #{task.Id} was not deleted.\n", ConsoleColor.Yellow);
                        Program.PauseAndClear();
                        break;
                    }
                    else
                    {
                        WriteColoredLine("\nInvalid input! Please enter 'y' or 'n'.\n", ConsoleColor.Red);
                        Program.PauseAndClear();
                    }
                }
            }
        }

        public bool Summary()
        {
            IEnumerable<Task> pool = GetVisibleTasks();
            string scopeLabel = IsEmployee() ? "My Tasks" : "All Visible Tasks";

            if (IsManager())
            {
                if (!TrySelectManagerScope("TASK MONITORING & VISUALIZATION", out pool, out scopeLabel))
                {
                    return false;
                }
                Console.Clear();
            }

            List<Task> scopedTasks = pool.ToList();
            int pending = scopedTasks.Count(t => t.Status == "Pending");
            int ongoing = scopedTasks.Count(t => t.Status == "Ongoing");
            int done = scopedTasks.Count(t => t.Status == "Done");

            WriteColoredLine($"===== TASK MONITORING & VISUALIZATION [{scopeLabel}] =====", ConsoleColor.Cyan);
            Console.WriteLine($"Total Tasks in Scope: {scopedTasks.Count}");
            WriteColored($"[Pending]: {pending} ", ConsoleColor.White);
            Console.Write("| ");
            WriteColored($"[Ongoing]: {ongoing} ", ConsoleColor.Yellow);
            Console.Write("| ");
            WriteColoredLine($"[Done]: {done}\n", ConsoleColor.Green);

            Console.WriteLine("Task Status Distribution Bar Graph:");
            Console.Write($"Pending ({pending}): ");
            WriteColoredLine(new string('█', pending), ConsoleColor.White);
            Console.Write($"Ongoing ({ongoing}): ");
            WriteColoredLine(new string('█', ongoing), ConsoleColor.Yellow);
            Console.Write($"Done    ({done}): ");
            WriteColoredLine(new string('█', done), ConsoleColor.Green);
            WriteColoredLine("=============================================\n", ConsoleColor.Cyan);
            return true;
        }
    }

    class Program
    {
        public static void PauseAndClear()
        {
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("\nPress any key to continue...");
            Console.ResetColor();
            Console.ReadKey(intercept: true);
            Console.Clear();
        }

        static void Main(string[] args)
        {
            TaskManager manager = new TaskManager();
            bool running = true;

            while (running)
            {
                bool loggedIn = false;
                while (!loggedIn && running)
                {
                    Console.ForegroundColor = ConsoleColor.Cyan;
                    Console.WriteLine("============================================================");
                    Console.WriteLine(" TASK MANAGEMENT SYSTEM ");
                    Console.WriteLine("============================================================");
                    Console.ResetColor();
                    Console.WriteLine("1. Login");
                    Console.WriteLine("2. Register New Account (Defaults to Employee)");
                    Console.WriteLine("3. Exit System");
                    Console.Write("Choose an option (1-3): ");

                    string authChoice = Console.ReadLine()?.Trim();

                    if (authChoice == "1")
                    {
                        Console.Clear();
                        loggedIn = manager.LoginUser();
                        if (loggedIn)
                        {
                            PauseAndClear();
                        }
                    }
                    else if (authChoice == "2")
                    {
                        Console.Clear();
                        bool registered = manager.RegisterUser();
                        if (registered)
                        {
                            PauseAndClear();
                        }
                    }
                    else if (authChoice == "3")
                    {
                        Console.Clear();
                        running = false;
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("Signing out..");
                        for (int i = 5; i > 0; i--)
                        {
                            Console.Write($"\rClosing in {i} seconds...");
                            System.Threading.Thread.Sleep(1000);
                        }
                        Console.WriteLine("\nSystem Closed!");
                        Console.ResetColor();
                        break;
                    }
                    else
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("Invalid choice. Enter 1, 2, or 3.\n");
                        Console.ResetColor();
                        PauseAndClear();
                    }
                }

                if (!running) break;

                bool inSession = true;
                while (inSession)
                {
                    bool isAdmin = manager.IsAdmin();
                    bool isManager = manager.IsManager();

                    Console.ForegroundColor = ConsoleColor.Cyan;
                    Console.WriteLine($" ================MAIN DASHBOARD [{manager.GetCurrentRole()}]================ ");
                    Console.ResetColor();

                    if (isAdmin)
                    {
                        Console.WriteLine("1. Add Task");
                        Console.WriteLine("2. View All Tasks");
                        Console.WriteLine("3. Update Task Status (Pending/Ongoing/Done)");
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("4. Delete Task (MANAGER / ADMIN)");
                        Console.ResetColor();
                        Console.WriteLine("5. View Summary & Bar Graph Visualization");
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("6. View Audit Logs (MANAGER / ADMIN)");
                        Console.WriteLine("7. View All Accounts (ADMIN ONLY)");
                        Console.WriteLine("8. Change User Role (ADMIN ONLY)");
                        Console.ResetColor();
                        Console.WriteLine("9. Search Tasks by Title");
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("10. Search Tasks by Assigned Name / Surname (MANAGER / ADMIN)");
                        Console.WriteLine("11. Manage / Reset Weekly Schedule (MANAGER / ADMIN)");
                        Console.ResetColor();
                        Console.WriteLine("12. View Weekly Schedule Table");
                        Console.WriteLine("13. Logout");
                        Console.Write("Choose a number (1-13): ");
                    }
                    else if (isManager)
                    {
                        Console.WriteLine("1. Add Task");
                        Console.WriteLine("2. View Employee Tasks");
                        Console.WriteLine("3. View My Tasks");
                        Console.WriteLine("4. Update Task Status (Pending/Ongoing/Done)");
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("5. Delete Task (MANAGER / ADMIN)");
                        Console.ResetColor();
                        Console.WriteLine("6. View Summary & Bar Graph Visualization");
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("7. View Audit Logs (MANAGER / ADMIN)");
                        Console.ResetColor();
                        Console.WriteLine("8. Search Tasks by Title");
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("9. Search Tasks by Assigned Name / Surname (MANAGER / ADMIN)");
                        Console.WriteLine("10. Manage / Reset Weekly Schedule (MANAGER / ADMIN)");
                        Console.ResetColor();
                        Console.WriteLine("11. View Weekly Schedule Table");
                        Console.WriteLine("12. Logout");
                        Console.Write("Choose a number (1-12): ");
                    }
                    else
                    {
                        Console.WriteLine("1. View My Tasks");
                        Console.WriteLine("2. Update Task Status (Pending/Ongoing/Done)");
                        Console.WriteLine("3. View Summary & Bar Graph Visualization");
                        Console.WriteLine("4. Search Tasks by Title");
                        Console.WriteLine("5. View My Weekly Schedule Table");
                        Console.WriteLine("6. Logout");
                        Console.Write("Choose a number (1-6): ");
                    }

                    string choice = Console.ReadLine()?.Trim() ?? "";

                    if (isAdmin)
                    {
                        switch (choice)
                        {
                            case "1":
                                Console.Clear();
                                if (manager.AddTask()) PauseAndClear();
                                break;
                            case "2":
                                Console.Clear();
                                manager.ViewTasks();
                                PauseAndClear();
                                break;
                            case "3":
                                Console.Clear();
                                if (manager.UpdateTaskStatus()) PauseAndClear();
                                break;
                            case "4":
                                Console.Clear();
                                if (manager.DeletingTask()) PauseAndClear();
                                break;
                            case "5":
                                Console.Clear();
                                if (manager.Summary()) PauseAndClear();
                                break;
                            case "6":
                                Console.Clear();
                                manager.ViewAuditLogs();
                                PauseAndClear();
                                break;
                            case "7":
                                Console.Clear();
                                manager.ViewAccounts();
                                PauseAndClear();
                                break;
                            case "8":
                                Console.Clear();
                                if (manager.ChangeUserRole()) PauseAndClear();
                                break;
                            case "9":
                                Console.Clear();
                                if (manager.SearchTasksByTitle()) PauseAndClear();
                                break;
                            case "10":
                                Console.Clear();
                                if (manager.SearchTasksByAssigned()) PauseAndClear();
                                break;
                            case "11":
                                Console.Clear();
                                if (manager.ManageWeeklySchedule()) PauseAndClear();
                                break;
                            case "12":
                                Console.Clear();
                                manager.ViewWeeklySchedule();
                                PauseAndClear();
                                break;
                            case "13":
                                manager.LogoutUser();
                                Console.Clear();
                                Console.ForegroundColor = ConsoleColor.Green;
                                Console.WriteLine("Logged out successfully.\n");
                                Console.ResetColor();
                                PauseAndClear();
                                inSession = false;
                                break;
                            default:
                                Console.ForegroundColor = ConsoleColor.Red;
                                Console.WriteLine("INVALID! Enter a number between 1-13.");
                                Console.ResetColor();
                                PauseAndClear();
                                break;
                        }
                    }
                    else if (isManager)
                    {
                        switch (choice)
                        {
                            case "1":
                                Console.Clear();
                                if (manager.AddTask()) PauseAndClear();
                                break;
                            case "2":
                                Console.Clear();
                                manager.ViewTasks();
                                PauseAndClear();
                                break;
                            case "3":
                                Console.Clear();
                                manager.ViewMyTasks();
                                PauseAndClear();
                                break;
                            case "4":
                                Console.Clear();
                                if (manager.UpdateTaskStatus()) PauseAndClear();
                                break;
                            case "5":
                                Console.Clear();
                                if (manager.DeletingTask()) PauseAndClear();
                                break;
                            case "6":
                                Console.Clear();
                                if (manager.Summary()) PauseAndClear();
                                break;
                            case "7":
                                Console.Clear();
                                manager.ViewAuditLogs();
                                PauseAndClear();
                                break;
                            case "8":
                                Console.Clear();
                                if (manager.SearchTasksByTitle()) PauseAndClear();
                                break;
                            case "9":
                                Console.Clear();
                                if (manager.SearchTasksByAssigned()) PauseAndClear();
                                break;
                            case "10":
                                Console.Clear();
                                if (manager.ManageWeeklySchedule()) PauseAndClear();
                                break;
                            case "11":
                                Console.Clear();
                                manager.ViewWeeklySchedule();
                                PauseAndClear();
                                break;
                            case "12":
                                manager.LogoutUser();
                                Console.Clear();
                                Console.ForegroundColor = ConsoleColor.Green;
                                Console.WriteLine("Logged out successfully.\n");
                                Console.ResetColor();
                                PauseAndClear();
                                inSession = false;
                                break;
                            default:
                                Console.ForegroundColor = ConsoleColor.Red;
                                Console.WriteLine("INVALID! Enter a number between 1-12.");
                                Console.ResetColor();
                                PauseAndClear();
                                break;
                        }
                    }
                    else
                    {
                        switch (choice)
                        {
                            case "1":
                                Console.Clear();
                                manager.ViewTasks();
                                PauseAndClear();
                                break;
                            case "2":
                                Console.Clear();
                                if (manager.UpdateTaskStatus()) PauseAndClear();
                                break;
                            case "3":
                                Console.Clear();
                                if (manager.Summary()) PauseAndClear();
                                break;
                            case "4":
                                Console.Clear();
                                if (manager.SearchTasksByTitle()) PauseAndClear();
                                break;
                            case "5":
                                Console.Clear();
                                manager.ViewWeeklySchedule();
                                PauseAndClear();
                                break;
                            case "6":
                                manager.LogoutUser();
                                Console.Clear();
                                Console.ForegroundColor = ConsoleColor.Green;
                                Console.WriteLine("Logged out successfully.\n");
                                Console.ResetColor();
                                PauseAndClear();
                                inSession = false;
                                break;
                            default:
                                Console.ForegroundColor = ConsoleColor.Red;
                                Console.WriteLine("INVALID! Enter a number between 1-6.");
                                Console.ResetColor();
                                PauseAndClear();
                                break;
                        }
                    }
                }
            }
        }
    }
}