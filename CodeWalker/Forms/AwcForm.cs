using CodeWalker.GameFiles;
using CodeWalker.Utils;
using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;
using System.ComponentModel;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace CodeWalker.Forms
{
    public partial class AwcForm : Form
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public AwcFile Awc { get; set; }

        private string fileName;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string FileName
        {
            get { return fileName; }
            set
            {
                fileName = value;
                UpdateFormTitle();
            }
        }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string FilePath { get; set; }

        private bool LoadingXml = false;

        private AudioPlayer Player = new AudioPlayer();

        private bool PositionScrolled = false;

        public AwcForm()
        {
            InitializeComponent();
        }

        private void UpdateFormTitle()
        {
            Text = fileName + " - AWC Player - CodeWalker by dexyfex";
        }

        private void UpdateXmlTextBox(string xml)
        {
            LoadingXml = true;
            XmlTextBox.Text = "";

            if (string.IsNullOrEmpty(xml))
            {
                LoadingXml = false;
                return;
            }


            Cursor = Cursors.WaitCursor;



            XmlTextBox.Text = xml;
            //XmlTextBox.IsChanged = false;
            XmlTextBox.EmptyUndoBuffer();

            Cursor = Cursors.Default;
            LoadingXml = false;
        }

        public void LoadAwc(AwcFile awc)
        {
            Awc = awc;
            DetailsPropertyGrid.SelectedObject = awc;

            fileName = awc?.Name;
            if (string.IsNullOrEmpty(fileName))
            {
                fileName = awc?.FileEntry?.Name;
            }

            PlayListView.Items.Clear();

            float totalLength = 0;
            if (awc.Streams != null)
            {
                var strlist = awc.Streams.ToList();
                strlist.Sort((a, b) => a.Name.CompareTo(b.Name));
                foreach (var audio in strlist)
                {
                    var stereo = (audio.ChannelStreams?.Length == 2);
                    if ((audio.StreamBlocks != null) && (!stereo)) continue;//don't display multichannel source audios
                    var name = audio.Name;
                    if (stereo) name = "(Stereo Playback)";
                    var item = PlayListView.Items.Add(name);
                    item.SubItems.Add(audio.Type);
                    item.SubItems.Add(audio.LengthStr);
                    item.SubItems.Add(TextUtil.GetBytesReadable(audio.ByteLength));
                    item.Tag = audio;
                    totalLength += audio.Length;
                }
            }

            LabelInfo.Text = awc.Streams.Length.ToString() + " track(s), Length: " + TimeSpan.FromSeconds((float)totalLength).ToString("h\\:mm\\:ss");
            UpdateFormTitle();
        }

        // RPF9 ('ADAT') bank: sounds decoded on play (Rpf9Awc + Concentus for Opus)
        private byte[] Rpf9Data;
        private string Rpf9Summary;

        public void LoadRpf9(string name, byte[] data, List<Rpf9Awc.Sound> sounds = null)
        {
            Awc = null;
            Rpf9Data = data;
            Rpf9Summary = null; //made when the XML tab is first shown
            fileName = name;
            PlayListView.BeginUpdate();
            PlayListView.Items.Clear();
            if (sounds == null) sounds = Rpf9Awc.Sounds(data);
            DetailsPropertyGrid.SelectedObject = null;
            double total = 0;
            foreach (var s in sounds)
            {
                var item = PlayListView.Items.Add(s.Name);
                var type = s.CodecText + " " + s.Rate + " Hz" + (s.Channels == 2 ? " stereo" : "");
                if (!s.Playable) type += " (export only)";
                item.SubItems.Add(type);
                item.SubItems.Add(TimeSpan.FromSeconds(s.Seconds).ToString(s.Seconds >= 3600 ? "h\\:mm\\:ss\\.f" : "m\\:ss\\.f"));
                item.SubItems.Add(TextUtil.GetBytesReadable(s.Bytes));
                item.Tag = s;
                total += s.Seconds;
            }
            PlayListView.EndUpdate();
            InfoText = sounds.Count.ToString() + " track(s), Length: " + TimeSpan.FromSeconds(total).ToString("h\\:mm\\:ss");
            LabelInfo.Text = InfoText;
            UpdateFormTitle();
        }

        private string InfoText; //LabelInfo's normal text, restored after decode / export messages
        private string ShownFeedError;

        public void LoadXml()
        {
            if ((Awc == null) && (Rpf9Data != null))
            {
                if (Rpf9Summary == null)
                {
                    try { Rpf9Summary = Rpf9Awc.Summary(Rpf9Data, fileName); }
                    catch (Exception ex) { Rpf9Summary = ex.Message; }
                }
                LoadingXml = true;
                XmlTextBox.Text = Rpf9Summary;
                LoadingXml = false;
                return;
            }
            if (Awc != null)
            {
                var xml = AwcXml.GetXml(Awc);
                UpdateXmlTextBox(xml);
            }
        }

        private void Stop()
        {
            Player.Stop();
            UpdateUI();
            UpdatePlayerButtons();
        }

        private void Play()
        {
            Stop();

            if (PlayListView.SelectedItems.Count == 1)
            {
                var item = PlayListView.SelectedItems[0];
                if (item.Tag is Rpf9Awc.Sound s6)
                {
                    if (!s6.Playable)
                    {
                        LabelInfo.Text = s6.CodecText + " can't be played here: right-click the file > Export XML.";
                    }
                    else
                    {
                        try
                        {
                            //decoded on a background thread while it plays (a long Opus track takes seconds to decode)
                            var data = Rpf9Data;
                            Player.LoadPcmStream(s6, s6.Rate > 0 ? s6.Rate : 48000, Math.Max(1, s6.Channels), (float)s6.Seconds, () => Rpf9Awc.DecodePcm(data, s6));
                            Player.SetVolume(VolumeTrackBar.Value / 100.0f);
                            Player.Play();
                        }
                        catch (Exception ex)
                        {
                            LabelInfo.Text = s6.Name + ": " + ex.Message;
                        }
                    }
                    UpdateUI();
                    UpdatePlayerButtons();
                    return;
                }
                var audio = item.Tag as AwcStream;
                var stereo = (audio?.ChannelStreams?.Length == 2);
                if (stereo)
                {
                    var name0 = audio.ChannelStreams[0].Name;
                    var left0 = name0.EndsWith("left") || name0.EndsWith(".l");
                    var f0 = left0 ? 1.0f : 0.0f;
                    var f1 = left0 ? 0.0f : 1.0f;
                    Player.LoadAudio(audio.ChannelStreams);
                    Player.SetVolume(VolumeTrackBar.Value / 100.0f);
                    Player.SetOutputMatrix(0, f0, f1);
                    Player.SetOutputMatrix(1, f1, f0);
                    Player.Play();
                }
                else if ((audio?.FormatChunk != null) || (audio?.StreamFormat != null))
                {
                    Player.LoadAudio(audio);
                    Player.SetVolume(VolumeTrackBar.Value / 100.0f);
                    Player.Play();
                }
                else if (audio.MidiChunk != null)
                {
                    //todo: play MIDI?
                }
            }

            UpdateUI();
            UpdatePlayerButtons();
        }

        private void PlayPrevious()
        {
            Stop();
            if (PlayListView.SelectedIndices.Count > 0)
            {
                var nextIndex = PlayListView.SelectedIndices[0] - 1;
                if (nextIndex >= 0)
                {
                    PlayListView.Items[nextIndex].Selected = true;
                    PlayListView.Items[nextIndex].Focused = true;
                    Play();
                }
            }
        }

        private void PlayNext()
        {
            Stop();
            if (PlayListView.SelectedIndices.Count > 0)
            {
                var nextIndex = PlayListView.SelectedIndices[0] + 1;
                if (nextIndex < PlayListView.Items.Count)
                {
                    PlayListView.Items[nextIndex].Selected = true;
                    PlayListView.Items[nextIndex].Focused = true;
                    Play();
                }
            }
        }

        private void Pause()
        {
            Player.Pause();
            UpdatePlayerButtons();
        }

        private void Resume()
        {
            Player.Resume();
            UpdatePlayerButtons();
        }

        private void UpdateUI()
        {
            if ((Player.State != AudioPlayer.PlayerState.Stopped) && Player.trackFinished)
            {
                if (chbAutoJump.Checked)
                    PlayNext();
                else
                    Stop();
            }

            if (Player.State != AudioPlayer.PlayerState.Stopped)
            {
                int playedMs = Player.PlayTimeMS;
                int totalMs = Player.TotalTimeMS;
                PositionTrackBar.Maximum = totalMs;
                PositionTrackBar.Value = playedMs < totalMs ? playedMs : totalMs;

                LabelTime.Text = TimeSpan.FromSeconds(playedMs / 1000).ToString("m\\:ss")
                    + " / " + TimeSpan.FromSeconds(totalMs / 1000).ToString("m\\:ss");
            }
            else
            {
                PositionTrackBar.Value = 0;
            }

            if (Rpf9Data != null)
            {
                var err = Player.FeedError;
                if ((err != null) && (err != ShownFeedError))
                {
                    ShownFeedError = err;
                    LabelInfo.Text = "Decode error: " + err;
                }
                else if (err == null && !Exporting)
                {
                    var t = Player.FeedDecoding ? InfoText + "  (decoding...)" : InfoText;
                    if (LabelInfo.Text != t) LabelInfo.Text = t;
                }
            }
        }

        private void UpdatePlayerButtons()
        {
            switch (Player.State)
            {
                case AudioPlayer.PlayerState.Playing:
                    PlayButton.Text = "\u275A\u275A";
                    StopButton.Enabled = true;
                    LabelTime.Visible = true;
                    break;
                case AudioPlayer.PlayerState.Paused:
                    PlayButton.Text = "\u25B6";
                    StopButton.Enabled = true;
                    LabelTime.Visible = true;
                    break;
                case AudioPlayer.PlayerState.Stopped:
                    PlayButton.Text = "\u25B6";
                    StopButton.Enabled = true;
                    LabelTime.Visible = false;
                    break;
            }
        }


        private void PlayButton_Click(object sender, EventArgs e)
        {
            switch (Player.State)
            {
                case AudioPlayer.PlayerState.Stopped:
                    Play();
                    break;
                case AudioPlayer.PlayerState.Playing:
                    Pause();
                    break;
                case AudioPlayer.PlayerState.Paused:
                    Resume();
                    break;
            }
        }

        private void StopButton_Click(object sender, EventArgs e)
        {
            Stop();
        }

        private void PrevButton_Click(object sender, EventArgs e)
        {
            PlayPrevious();
        }

        private void NextButton_Click(object sender, EventArgs e)
        {
            PlayNext();
        }

        private void PositionTrackBar_Scroll(object sender, EventArgs e)
        {
            PositionScrolled = true;

            var t = PositionTrackBar.Value / 1000.0f;

            Player.Seek(t);
        }

        private void PositionTrackBar_MouseUp(object sender, MouseEventArgs e)
        {
            if (PositionScrolled)
            {
                PositionScrolled = false;
                return;
            }
            PositionScrolled = false;

            var f = Math.Min(Math.Max((e.X-13.0f) / (PositionTrackBar.Width-26.0f), 0.0f), 1.0f);
            var v = f * (PositionTrackBar.Maximum / 1000.0f);

            Player.Seek(v);
        }

        private void VolumeTrackBar_Scroll(object sender, EventArgs e)
        {
            Player.SetVolume((float)VolumeTrackBar.Value / 100);
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            UpdateUI();
        }

        private void PlayListView_DoubleClick(object sender, EventArgs e)
        {
            Play();
        }

        private void AwcForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            Stop();
            Player.DisposeAudio();
        }

        private void ExportAsWav_Click(object sender, EventArgs e)
        {
            if (PlayListView.SelectedItems.Count == 1)
            {
                var item = PlayListView.SelectedItems[0];
                if (item.Tag is Rpf9Awc.Sound s6)
                {
                    if (!s6.Playable)
                    {
                        MessageBox.Show(s6.CodecText + " can't be decoded here: right-click the file > Export XML writes it raw.");
                        return;
                    }
                    saveFileDialog.FileName = s6.Name + ".wav";
                    if (saveFileDialog.ShowDialog() == DialogResult.OK)
                    {
                        //decode off the UI thread: a long track takes seconds
                        var fn = saveFileDialog.FileName;
                        var data = Rpf9Data;
                        Exporting = true;
                        LabelInfo.Text = "Exporting " + s6.Name + "...";
                        Task.Run(() => File.WriteAllBytes(fn, Rpf9Awc.DecodeWav(data, s6))).ContinueWith(t =>
                        {
                            Exporting = false;
                            if (IsDisposed) return;
                            if (t.Exception != null) MessageBox.Show("Error saving " + fn + ":\n" + t.Exception.InnerException?.Message);
                            LabelInfo.Text = t.Exception == null ? "Saved " + fn : InfoText;
                        }, TaskScheduler.FromCurrentSynchronizationContext());
                    }
                    return;
                }
                var audio = item.Tag as AwcStream;
                var stereo = (audio?.ChannelStreams?.Length == 2);

                if (stereo)
                {
                    MessageBox.Show("Sorry, export for stereo output is not currently available.");
                    return;
                }

                var ext = ".wav";
                if (audio?.MidiChunk != null)
                {
                    ext = ".midi";
                }

                saveFileDialog.FileName = audio.Name + ext;
                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    if (audio?.MidiChunk != null)
                    {
                        File.WriteAllBytes(saveFileDialog.FileName, audio.MidiChunk.Data);
                    }
                    else if ((audio?.FormatChunk != null) || (audio?.StreamFormat != null))
                    {
                        Stream wavStream = audio.GetWavStream();
                        FileStream stream = File.Create(saveFileDialog.FileName);
                        wavStream.CopyTo(stream);
                        stream.Close();
                        wavStream.Close();
                    }

                }
            }
        }

        private void PlayListView_SelectedIndexChanged(object sender, EventArgs e)
        {
            ExportAsWav.Text = "Export as .wav";
            if (PlayListView.SelectedItems.Count == 1)
            {
                var item = PlayListView.SelectedItems[0];
                var audio = item.Tag as AwcStream;
                if (audio?.MidiChunk != null)
                {
                    ExportAsWav.Text = "Export as .midi";
                }
            }
        }

        private bool Exporting;

        // column sorting: click a header to sort, click again to reverse
        private int SortColumn = -1;
        private bool SortDesc;

        private void PlayListView_ColumnClick(object sender, ColumnClickEventArgs e)
        {
            if (e.Column == SortColumn) SortDesc = !SortDesc;
            else { SortColumn = e.Column; SortDesc = false; }
            var sel = PlayListView.SelectedItems.Count > 0 ? PlayListView.SelectedItems[0] : null;
            PlayListView.BeginUpdate();
            PlayListView.ListViewItemSorter = new ItemSorter(SortColumn, SortDesc);
            PlayListView.Sort();
            PlayListView.EndUpdate();
            sel?.EnsureVisible();
        }

        private class ItemSorter : System.Collections.IComparer
        {
            private readonly int col; private readonly bool desc;
            public ItemSorter(int col, bool desc) { this.col = col; this.desc = desc; }

            // numbers for the length and size columns, from the row's sound (the cell text is formatted)
            private static double Num(ListViewItem it, int col)
            {
                if (it.Tag is Rpf9Awc.Sound s) return col == 2 ? s.Seconds : s.Bytes;
                if (it.Tag is AwcStream a) return col == 2 ? a.Length : a.ByteLength;
                return 0;
            }

            public int Compare(object x, object y)
            {
                var a = (ListViewItem)x; var b = (ListViewItem)y;
                int r;
                if (col == 2 || col == 3) r = Num(a, col).CompareTo(Num(b, col));
                else
                {
                    var sa = col < a.SubItems.Count ? a.SubItems[col].Text : "";
                    var sb = col < b.SubItems.Count ? b.SubItems[col].Text : "";
                    r = string.Compare(sa, sb, StringComparison.OrdinalIgnoreCase);
                }
                if (r == 0) r = string.Compare(a.Text, b.Text, StringComparison.OrdinalIgnoreCase);
                return desc ? -r : r;
            }
        }

        private void MainTabControl_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (MainTabControl.SelectedTab == XmlTabPage)
            {
                if (string.IsNullOrEmpty(XmlTextBox.Text))
                {
                    LoadXml();
                }
            }
        }

        private void XmlTextBox_TextChanged(object sender, EventArgs e)
        {
            if (!LoadingXml)
            {

            }
        }
    }
}
