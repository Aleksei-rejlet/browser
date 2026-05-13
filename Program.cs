// browser, can you believe it omg
//
//
//
// !IMPORTANT READ IT!
//
//
// I tried to write as much as possible comments to explain each part of the code for clarity.
//all in my style so please read them i tried my best :)



// dependencies 
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Browser
{
    static class Program
    {
        // mark in windows forms for main method
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();          // enables Windows visual styles
            Application.SetCompatibleTextRenderingDefault(false);  // compatibility for text rendering
            Application.Run(new MainForm());       // run main browser form
        }
    }

    public class MainForm : Form
    {
        // UI controls
        private MenuStrip menu;
        private ToolStripMenuItem fileMenu, bookmarksMenu, historyMenu, viewMenu;
        private ToolStripMenuItem setHomepageMenuItem, exitMenuItem;
        private ToolStripMenuItem addBookmarkMenuItem, manageBookmarksMenuItem;
        private ToolStripMenuItem clearHistoryMenuItem;
        private ToolStripMenuItem reloadMenuItem;
        private ToolStrip toolBar;
        private ToolStripButton backBtn, forwardBtn, homeBtn, reloadBtn;
        private ToolStripSpringTextBox addressBox;
        private ToolStripButton goBtn;
        private SplitContainer mainSplit; // left: page display, right: side panels
        private SplitContainer rightSplit; // right top: links/bookmarks, right bottom: history
        private TableLayoutPanel pageLayout;
        private Label titleLabel, statusLabel;
        private TextBox htmlTextBox; // raw HTML display as mentioned in cw specs
        private ListBox linksListBox;
        private ListView bookmarksListView;
        private ListView historyListView;
        //managers
        private readonly HttpBrowserClient httpClient;
        private readonly SettingsManager settings;
        private readonly BookmarkManager bookmarkManager;
        private readonly HistoryManager historyManager;
        //state
        private int historyIndex = -1; // index of current in historyManager.Entries
        private string currentUrl = null;
        //app data paths
        private readonly string dataFolder;

        public MainForm()
        {
            // collecting personal information on your personal machine
            dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Browser");
            Directory.CreateDirectory(dataFolder);
            settings = new SettingsManager(dataFolder);
            bookmarkManager = new BookmarkManager(dataFolder);
            historyManager = new HistoryManager(dataFolder);
            httpClient = new HttpBrowserClient();

            InitializeComponent();

            //load startup state
            LoadBookmarksToList();
            LoadHistoryToList();

            // start at homepage
            var home = settings.Homepage ?? "http://www.hw.ac.uk";
            addressBox.Text = home;
            _ = NavigateToAsync(home, addToHistory: true);
        }

        private void InitializeComponent()
        {
            // initialisation of form
            Text = "Browser by me(Alex Evgrafov)";
            Width = 1200;
            Height = 820;
            MinimumSize = new System.Drawing.Size(900, 600);
            StartPosition = FormStartPosition.CenterScreen;
            // menu for every item at the top part
            menu = new MenuStrip();
            fileMenu = new ToolStripMenuItem("&File");
            setHomepageMenuItem = new ToolStripMenuItem("Set &Homepage...", null, OnSetHomepage) { ShortcutKeys = Keys.Control | Keys.H };
            exitMenuItem = new ToolStripMenuItem("E&xit", null, (s, e) => this.Close()) { ShortcutKeys = Keys.Control | Keys.Q };
            fileMenu.DropDownItems.AddRange(new ToolStripItem[] { setHomepageMenuItem, new ToolStripSeparator(), exitMenuItem });

            bookmarksMenu = new ToolStripMenuItem("&Bookmarks");
            addBookmarkMenuItem = new ToolStripMenuItem("&Add Bookmark", null, (s, e) => AddBookmarkFromCurrent()) { ShortcutKeys = Keys.Control | Keys.D };
            manageBookmarksMenuItem = new ToolStripMenuItem("&Manage Bookmarks...", null, (s, e) => ShowManageBookmarksDialog());
            bookmarksMenu.DropDownItems.AddRange(new ToolStripItem[] { addBookmarkMenuItem, manageBookmarksMenuItem });

            historyMenu = new ToolStripMenuItem("&History");
            clearHistoryMenuItem = new ToolStripMenuItem("&Clear History", null, (s, e) => { historyManager.Clear(); LoadHistoryToList(); }) { ShortcutKeys = Keys.Control | Keys.L };
            historyMenu.DropDownItems.AddRange(new ToolStripItem[] { clearHistoryMenuItem });

            viewMenu = new ToolStripMenuItem("&View");
            reloadMenuItem = new ToolStripMenuItem("&Reload", null, async (s, e) => await Reload()) { ShortcutKeys = Keys.F5 };
            viewMenu.DropDownItems.Add(reloadMenuItem);

            //adding menus to menu strip
            menu.Items.AddRange(new ToolStripItem[] { fileMenu, bookmarksMenu, historyMenu, viewMenu });
            MainMenuStrip = menu;

            // toolstrip with icons from unicode so everyone can see them
            toolBar = new ToolStrip();
            backBtn = new ToolStripButton("◀") { ToolTipText = "Back (Alt+Left)" };
            forwardBtn = new ToolStripButton("▶") { ToolTipText = "Forward (Alt+Right)" };
            homeBtn = new ToolStripButton("⌂") { ToolTipText = "Home (Ctrl+Home)" };
            reloadBtn = new ToolStripButton("⟳") { ToolTipText = "Reload (F5)" };
            addressBox = new ToolStripSpringTextBox() { AutoSize = true, Width = 800 };
            goBtn = new ToolStripButton("Go");

            // event handlers for toolbar buttons
            backBtn.Click += async (_, __) => await NavigateBack();
            forwardBtn.Click += async (_, __) => await NavigateForward();
            homeBtn.Click += async (_, __) => { var hp = settings.Homepage ?? "http://www.hw.ac.uk"; addressBox.Text = hp; await NavigateToAsync(hp, addToHistory: true); };
            reloadBtn.Click += async (_, __) => await Reload();
            goBtn.Click += async (_, __) => await NavigateToAsync(addressBox.Text.Trim(), addToHistory: true);


            addressBox.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await NavigateToAsync(addressBox.Text.Trim(), addToHistory: true); } };

            toolBar.Items.AddRange(new ToolStripItem[] { backBtn, forwardBtn, new ToolStripSeparator(), homeBtn, new ToolStripSeparator(), reloadBtn, addressBox, goBtn });
            toolBar.Dock = DockStyle.Top;


            //main layout, use SplitContainers so parts resize properly
            mainSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            //top - page content and sidebar; bottom - status
            mainSplit.SplitterDistance = ClientSize.Height - 120;
            mainSplit.Panel2MinSize = 30;
            //creating root layout with fixed rows for menu, toolbar, and content
            var rootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(0)
            };

            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));  //menu
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));  //toolbar
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); //main content

            menu.Dock = DockStyle.Fill;
            toolBar.Dock = DockStyle.Fill;
            mainSplit.Dock = DockStyle.Fill;

            rootLayout.Controls.Add(menu, 0, 0);
            rootLayout.Controls.Add(toolBar, 0, 1);
            rootLayout.Controls.Add(mainSplit, 0, 2);

            Controls.Add(rootLayout);

            //right side split, links/bookmarks top, history bottom
            rightSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            rightSplit.SplitterDistance = (int)(mainSplit.Height * 0.5);
            rightSplit.Panel2MinSize = 100;

            //left panel, page display (title + html)
            pageLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            pageLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            pageLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            titleLabel = new Label { Text = "Title: ", AutoSize = false, Dock = DockStyle.Top, Height = 26 };
            htmlTextBox = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, Dock = DockStyle.Fill, WordWrap = false, Font = new System.Drawing.Font("Consolas", 9) };
            // adding to page layout
            pageLayout.Controls.Add(titleLabel, 0, 0);
            pageLayout.Controls.Add(htmlTextBox, 0, 1);

            //right top, first 5 links + bookmarks
            var rightTopPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
            rightTopPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // label links
            rightTopPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50)); // links list
            rightTopPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // label bookmarks
            rightTopPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50)); // bookmarks

            //right top, links
            var linksLabel = new Label { Text = "First 5 links on page", Dock = DockStyle.Fill, Height = 20 };
            linksListBox = new ListBox { Dock = DockStyle.Fill };
            linksListBox.DoubleClick += async (_, __) => { if (linksListBox.SelectedItem != null) await NavigateToAsync(linksListBox.SelectedItem.ToString(), addToHistory: true); };
            //right top, bookmarks
            var bookmarksLabel = new Label { Text = "Bookmarks", Dock = DockStyle.Fill, Height = 20 };
            bookmarksListView = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
            bookmarksListView.Columns.Add("Name", 80);
            bookmarksListView.Columns.Add("URL", 300);
            bookmarksListView.DoubleClick += async (_, __) => { if (bookmarksListView.SelectedItems.Count > 0) await NavigateToAsync(bookmarksListView.SelectedItems[0].SubItems[1].Text, addToHistory: true); };
            // adding to right top panel
            rightTopPanel.Controls.Add(linksLabel, 0, 0);
            rightTopPanel.Controls.Add(linksListBox, 0, 1);
            rightTopPanel.Controls.Add(bookmarksLabel, 0, 2);
            rightTopPanel.Controls.Add(bookmarksListView, 0, 3);

            rightSplit.Panel1.Controls.Add(rightTopPanel);

            // right bottom, history
            var rightBottomPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            rightBottomPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rightBottomPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            // history
            var historyLabel = new Label { Text = "History", Dock = DockStyle.Fill, Height = 20 };
            historyListView = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
            historyListView.Columns.Add("When", 140);
            historyListView.Columns.Add("URL", 300);
            historyListView.DoubleClick += async (_, __) =>
            {
                if (historyListView.SelectedItems.Count > 0)
                {
                    var url = historyListView.SelectedItems[0].SubItems[1].Text;
                    await NavigateToAsync(url, addToHistory: true);
                }
            };
            // adding to right bottom panel
            rightBottomPanel.Controls.Add(historyLabel, 0, 0);
            rightBottomPanel.Controls.Add(historyListView, 0, 1);
            rightSplit.Panel2.Controls.Add(rightBottomPanel);

            // combine left and right into mainSplit top panel
            var horizontalSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical };
            horizontalSplit.SplitterDistance = (int)(ClientSize.Width * 0.7);
            horizontalSplit.Panel1.Controls.Add(pageLayout);
            horizontalSplit.Panel2.Controls.Add(rightSplit);

            mainSplit.Panel1.Controls.Add(horizontalSplit);

            // status bar at bottom
            statusLabel = new Label { Dock = DockStyle.Fill, Height = 24, Text = "Ready" };
            mainSplit.Panel2.Controls.Add(statusLabel);

            // final docking
            mainSplit.Dock = DockStyle.Fill;

            // keyboard shortcuts for back/forward
            this.KeyPreview = true;
            this.KeyDown += MainForm_KeyDown;

        }
        // reload current page function
        private async Task Reload()
        {
            if (!string.IsNullOrEmpty(currentUrl))
            {
                await NavigateToAsync(currentUrl, addToHistory: false); // reload shouldn't add duplicate entry
            }
        }
        // navigate back function
        private async Task NavigateBack()
        {
            if (historyManager.Entries.Count == 0) return;
            if (historyIndex > 0)
            {
                historyIndex--;
                var url = historyManager.Entries[historyIndex].Url;
                addressBox.Text = url;
                await NavigateToAsync(url, addToHistory: false);
            }
        }
        // navigate forward function
        private async Task NavigateForward()
        {
            if (historyManager.Entries.Count == 0) return;
            if (historyIndex + 1 < historyManager.Entries.Count)
            {
                historyIndex++;
                var url = historyManager.Entries[historyIndex].Url;
                addressBox.Text = url;
                await NavigateToAsync(url, addToHistory: false);
            }
        }
        // main navigation function
        private async Task NavigateToAsync(string urlText, bool addToHistory)
        {
            if (string.IsNullOrWhiteSpace(urlText)) return;
            var url = NormalizeUrl(urlText);
            addressBox.Text = url;
            statusLabel.Text = "Fetching...";
            titleLabel.Text = "Title: ";
            // clear previous content
            try
            {
                var result = await httpClient.GetAsync(url);
                currentUrl = url;

                // update UI with results
                statusLabel.Text = $"Status: {(int)result.StatusCode} {result.StatusCode}";
                var title = HtmlHelpers.ExtractTitle(result.Html);
                titleLabel.Text = $"Title: {title}";

                // display raw HTML
                htmlTextBox.Text = result.Html;

                // extract first 5 links
                var links = HtmlHelpers.ExtractLinks(result.Html, result.BaseUri, 5);
                linksListBox.Items.Clear();
                foreach (var l in links) linksListBox.Items.Add(l);

                // update history
                if (addToHistory)
                {
                    historyManager.Add(url);
                    historyIndex = historyManager.Entries.Count - 1;
                    LoadHistoryToList();
                }
                else
                {
                    // ensure historyIndex is valid
                    historyIndex = Math.Max(0, Math.Min(historyIndex, historyManager.Entries.Count - 1));
                }
            }// catching exceptions for network errors and timeouts
            catch (HttpRequestException hre)
            {
                statusLabel.Text = $"Network Error: {hre.Message}";
                htmlTextBox.Text = $"Network error: {hre.Message}";
            }
            catch (TaskCanceledException)
            {
                statusLabel.Text = "Error: Request timed out";
                htmlTextBox.Text = "Request timed out";
            }
            catch (Exception ex)
            {
                statusLabel.Text = $"Error: {ex.Message}";
                htmlTextBox.Text = $"Unhandled error: {ex.Message}";
            }
        }
        // normalize URL function
        private string NormalizeUrl(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return input;
            // If input like "example.com" add https://
            if (!Regex.IsMatch(input, @"^\w+://"))
            {
                input = "https://" + input;
            }
            return input;
        }
        // load bookmarks into list view
        private void LoadBookmarksToList()
        {
            bookmarksListView.Items.Clear();
            foreach (var bm in bookmarkManager.Bookmarks)
            {
                var item = new ListViewItem(new[] { bm.Name ?? bm.Url, bm.Url });
                bookmarksListView.Items.Add(item);
            }
        }
        //load history into list view
        private void LoadHistoryToList()
        {
            historyListView.Items.Clear();
            // display in reverse order (most recent first)
            for (int i = historyManager.Entries.Count - 1; i >= 0; i--)
            {
                var e = historyManager.Entries[i];
                var item = new ListViewItem(new[] { e.When.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"), e.Url });
                historyListView.Items.Add(item);
            }
            // adjust historyIndex if needed
            if (historyManager.Entries.Count > 0 && historyIndex < 0) historyIndex = historyManager.Entries.Count - 1;
        }
        // add bookmark from current URL
        private void AddBookmarkFromCurrent()
        {
            var url = addressBox.Text.Trim();
            if (string.IsNullOrEmpty(url)) return;
            var dlg = new BookmarkEditorDialog(url, name: null);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                bookmarkManager.Add(new Bookmark { Name = dlg.BookmarkName, Url = NormalizeUrl(dlg.BookmarkUrl) });
                LoadBookmarksToList();
            }
        }
        // manage bookmarks dialog
        private void ShowManageBookmarksDialog()
        {
            using (var f = new Form() { Text = "Manage Bookmarks", Width = 600, Height = 400, StartPosition = FormStartPosition.CenterParent })
            {
                var lv = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
                lv.Columns.Add("Name", 200);
                lv.Columns.Add("URL", 350);
                foreach (var bm in bookmarkManager.Bookmarks) lv.Items.Add(new ListViewItem(new[] { bm.Name ?? bm.Url, bm.Url }));

                var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40 };
                var addBtn = new Button { Text = "Add" };
                var editBtn = new Button { Text = "Edit" };
                var delBtn = new Button { Text = "Delete" };
                // event handlers for buttons
                addBtn.Click += (s, e) =>
                {
                    var ed = new BookmarkEditorDialog("", "");
                    if (ed.ShowDialog(f) == DialogResult.OK)
                    {
                        bookmarkManager.Add(new Bookmark { Name = ed.BookmarkName, Url = NormalizeUrl(ed.BookmarkUrl) });
                        lv.Items.Add(new ListViewItem(new[] { ed.BookmarkName, NormalizeUrl(ed.BookmarkUrl) }));
                    }
                };
                editBtn.Click += (s, e) =>
                {
                    if (lv.SelectedItems.Count == 0) return;
                    var it = lv.SelectedItems[0];
                    var oldUrl = it.SubItems[1].Text;
                    var ed = new BookmarkEditorDialog(oldUrl, it.SubItems[0].Text);
                    if (ed.ShowDialog(f) == DialogResult.OK)
                    {
                        bookmarkManager.Update(oldUrl, new Bookmark { Name = ed.BookmarkName, Url = NormalizeUrl(ed.BookmarkUrl) });
                        it.SubItems[0].Text = ed.BookmarkName;
                        it.SubItems[1].Text = NormalizeUrl(ed.BookmarkUrl);
                    }
                };
                delBtn.Click += (s, e) =>
                {
                    if (lv.SelectedItems.Count == 0) return;
                    var it = lv.SelectedItems[0];
                    var url = it.SubItems[1].Text;
                    if (MessageBox.Show(f, "Delete bookmark?", "Confirm", MessageBoxButtons.YesNo) == DialogResult.Yes)
                    {
                        bookmarkManager.Delete(url);
                        lv.Items.Remove(it);
                    }
                };
                // adding buttons to panel
                btnPanel.Controls.AddRange(new Control[] { addBtn, editBtn, delBtn });
                f.Controls.Add(lv);
                f.Controls.Add(btnPanel);
                f.ShowDialog(this);
                // after dialog closed, refresh main list
                LoadBookmarksToList();
            }
        }
        // set homepage dialog
        private void OnSetHomepage(object sender, EventArgs e)
        {
            using (var f = new Form { Text = "Set Homepage", Width = 480, Height = 160, StartPosition = FormStartPosition.CenterParent })
            {
                var tb = new TextBox { Dock = DockStyle.Top, Text = settings.Homepage ?? "http://www.hw.ac.uk" };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom };
                f.Controls.Add(ok);
                f.Controls.Add(tb);
                f.AcceptButton = ok;
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    settings.Homepage = tb.Text.Trim();
                    settings.Save();
                }
            }
        }
        // keyboard shortcuts for back/forward
        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            // Alt+Left / Alt+Right for back/forward
            if (e.Alt && e.KeyCode == Keys.Left) { _ = NavigateBack(); e.SuppressKeyPress = true; }
            if (e.Alt && e.KeyCode == Keys.Right) { _ = NavigateForward(); e.SuppressKeyPress = true; }
        }
        // save state on closing
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // save settings, bookmarks, history
            settings.Save();
            bookmarkManager.Save();
            historyManager.Save();
            base.OnFormClosing(e);
        }
    }

    #region Networking and Helpers
    // simple HTTP client for fetching pages
    class HttpBrowserClient
    {
        private readonly HttpClient client;
        public HttpBrowserClient()
        {
            client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(15);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("BrowserCoursework/1.0");
        }
        // fetch URL and return result
        public async Task<BrowserResult> GetAsync(string url)
        {
            var response = await client.GetAsync(url);
            var html = await response.Content.ReadAsStringAsync();
            var baseUri = response.RequestMessage.RequestUri;
            return new BrowserResult { StatusCode = response.StatusCode, Html = html, BaseUri = baseUri };
        }
    }
    // result of browser fetch
    class BrowserResult
    {
        public System.Net.HttpStatusCode StatusCode { get; set; }
        public string Html { get; set; }
        public Uri BaseUri { get; set; }
    }
    // HTML parsing helpers
    static class HtmlHelpers
    {
        // Extract title from HTML
        public static string ExtractTitle(string html)
        {
            if (string.IsNullOrEmpty(html)) return "";
            var m = Regex.Match(html, @"<title[^>]*>(.*?)<\/title>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (m.Success)
            {
                var s = Regex.Replace(m.Groups[1].Value, @"\s+", " ").Trim();
                return s;
            }
            return "";
        }

        // Extract first n links from HTML
        public static List<string> ExtractLinks(string html, Uri baseUri, int n = 5)
        {
            var results = new List<string>();
            if (string.IsNullOrEmpty(html)) return results;

            // regex to find href attributes in <a> tags
            foreach (Match m in Regex.Matches(html, @"<a\b[^>]*\bhref\s*=\s*(?:'([^']*)'|""([^""]*)""|([^\s>]+))", RegexOptions.IgnoreCase))
            {
                string href = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
                if (string.IsNullOrWhiteSpace(href)) continue;
                if (href.StartsWith("#")) continue;
                if (href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)) continue;

                try
                {
                    // resolve relative URLs
                    if (Uri.TryCreate(href, UriKind.Absolute, out Uri abs))
                    {
                        results.Add(abs.ToString());
                    }
                    else if (baseUri != null && Uri.TryCreate(baseUri, href, out Uri rel))
                    {
                        results.Add(rel.ToString());
                    }
                }
                catch { /* ignore malformed */ }

                if (results.Count >= n) break;
            }
            return results;
        }
    }

    #endregion

    #region Persistence Managers
    // settings manager
    class SettingsManager
    {
        private readonly string filePath;
        public string Homepage { get; set; }

        public SettingsManager(string dataFolder)
        {
            filePath = Path.Combine(dataFolder, "settings.json");
            Load();
            if (string.IsNullOrWhiteSpace(Homepage)) Homepage = "http://www.hw.ac.uk";
        }
        // load settings from file
        public void Load()
        {
            try
            {
                if (!File.Exists(filePath)) return;
                var json = File.ReadAllText(filePath);
                var doc = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                if (doc != null && doc.TryGetValue("homepage", out var hp)) Homepage = hp;
            }
            catch { /* ignore - use defaults */ }
        }
        // save settings to file
        public void Save()
        {
            try
            {
                var doc = new Dictionary<string, string> { { "homepage", Homepage ?? "http://www.hw.ac.uk" } };
                File.WriteAllText(filePath, JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { /* ignore */ }
        }
    }
    // bookmark manager
    class Bookmark
    {
        public string Name { get; set; }
        public string Url { get; set; }
    }
    // bookmark manager
    class BookmarkManager
    {// path to bookmarks file
        private readonly string filePath;
        public List<Bookmark> Bookmarks { get; } = new List<Bookmark>();
        //  constructor
        public BookmarkManager(string dataFolder)
        {
            filePath = Path.Combine(dataFolder, "bookmarks.json");
            Load();
        }
        // add bookmark if not duplicate
        public void Add(Bookmark b)
        {
            if (b == null || string.IsNullOrWhiteSpace(b.Url)) return;
            var normalized = b.Url.Trim();
            if (Bookmarks.Exists(x => x.Url.Equals(normalized, StringComparison.OrdinalIgnoreCase))) return;
            Bookmarks.Add(new Bookmark { Name = b.Name, Url = normalized });
            Save();
        }
        //  update existing bookmark
        public void Update(string oldUrl, Bookmark updated)
        {
            var idx = Bookmarks.FindIndex(x => x.Url.Equals(oldUrl, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                Bookmarks[idx] = new Bookmark { Name = updated.Name, Url = updated.Url };
                Save();
            }
        }
        // delete bookmark by URL
        public void Delete(string url)
        {
            Bookmarks.RemoveAll(x => x.Url.Equals(url, StringComparison.OrdinalIgnoreCase));
            Save();
        }
        // load bookmarks from file
        public void Load()
        {
            try
            {
                if (!File.Exists(filePath)) return;
                var json = File.ReadAllText(filePath);
                var list = JsonSerializer.Deserialize<List<Bookmark>>(json);
                if (list != null) { Bookmarks.Clear(); Bookmarks.AddRange(list); }
            }
            catch { /* ignore */ }
        }
        // save bookmarks to file
        public void Save()
        {
            try
            {
                File.WriteAllText(filePath, JsonSerializer.Serialize(Bookmarks, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { /* ignore */ }
        }
    }
    // history manager
    class HistoryEntry
    {
        public string Url { get; set; }
        public DateTime When { get; set; } = DateTime.UtcNow;
    }
    //  history manager
    class HistoryManager
    {// path to history file
        private readonly string filePath;
        public List<HistoryEntry> Entries { get; } = new List<HistoryEntry>();
        // constructor
        public HistoryManager(string dataFolder)
        {
            filePath = Path.Combine(dataFolder, "history.json");
            Load();
        }

        // add history entry
        public void Add(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            if (Entries.Count > 0 && Entries[Entries.Count - 1].Url.Equals(url, StringComparison.OrdinalIgnoreCase)) return;
            Entries.Add(new HistoryEntry { Url = url, When = DateTime.UtcNow });
            Save();
        }
        // clear history
        public void Clear()
        {
            Entries.Clear();
            Save();
        }
        // load history from file
        public void Load()
        {
            try
            {// if file doesn't exist, nothing to load
                if (!File.Exists(filePath)) return;
                var json = File.ReadAllText(filePath);
                var list = JsonSerializer.Deserialize<List<HistoryEntry>>(json);
                if (list != null) { Entries.Clear(); Entries.AddRange(list); }
            }
            catch { /* ignore */ }
        }
        // save history to file
        public void Save()
        {
            try
            {
                File.WriteAllText(filePath, JsonSerializer.Serialize(Entries, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { /* ignore */ }
        }
    }

    #endregion

    #region Small UI Dialogs

    // bookmark editor dialog
    class BookmarkEditorDialog : Form
    {
        private TextBox txtUrl;
        private TextBox txtName;
        private Button okButton;
        public string BookmarkUrl => txtUrl.Text.Trim();
        public string BookmarkName => string.IsNullOrWhiteSpace(txtName.Text) ? txtUrl.Text.Trim() : txtName.Text.Trim();
        // constructor
        public BookmarkEditorDialog(string url, string name)
        {
            Text = "Bookmark Editor";
            Width = 480;
            Height = 180;
            StartPosition = FormStartPosition.CenterParent;
            txtUrl = new TextBox { Dock = DockStyle.Top, Text = url ?? "" };
            txtName = new TextBox { Dock = DockStyle.Top, Text = name ?? "" };
            okButton = new Button { Text = "OK", Dock = DockStyle.Bottom, DialogResult = DialogResult.OK };
            Controls.Add(okButton);
            Controls.Add(txtName);
            Controls.Add(txtUrl);
            AcceptButton = okButton;
        }
    }
    // ToolStripTextBox that expands to fill available space (helper function for address bar)
    public class ToolStripSpringTextBox : ToolStripTextBox
    {
        public override Size GetPreferredSize(Size constrainingSize)
        {
            // If not on a ToolStrip yet, use base size
            if (Owner == null)
                return base.GetPreferredSize(constrainingSize);

            // Calculate remaining width on the ToolStrip
            int width = Owner.DisplayRectangle.Width;
            foreach (ToolStripItem item in Owner.Items)
            {
                if (item != this && item.Visible)
                    width -= item.Width + item.Margin.Horizontal;
            }
        
            // Use at least 900px, but expand if more space is available
            width = Math.Max(500, width - 30); // -30 for padding
            var size = base.GetPreferredSize(constrainingSize);
            return new Size(width, size.Height);
        }
    }
    #endregion
}
