using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using NetRadio.cls;
using System.ComponentModel;

namespace NetRadio;

public partial class FrmSchedule : Form
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal List<string> StationsList
    {
        get => stations; 
        set => stations = value;
    }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal ListView ActionListView
    {
        get => aLV;        
        set => aLV = value;
    }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal CheckBox RepeatActionsDaily
    {
        get => cbRepeatActionsDaily;
        set => cbRepeatActionsDaily = value;
    }

    private List<string> stations = [];
    private bool checkFromDoubleClick = false;
    //private readonly string helpText = "Unfortunately, it is currently not possible to set daily repeating\ntasks. This is to prevent a PC from shutting down accidentally.\nIf you want a task from the previous day to repeat, you have\nto manually activate its checkbox every day.";

    public FrmSchedule()
    {
        InitializeComponent();
        Lng.Apply(this); // übersetzt alle Designer-Texte, falls nicht Englisch eingestellt ist
    }

    private void FrmSchedule_Load(object sender, EventArgs e)
    {
        var items = new ListViewItem[aLV.Items.Count]; // Liste der ListViewItems erstellen, um die Sortierung durchzuführen
        aLV.Items.CopyTo(items, 0);
        Array.Sort(items, (x, y) =>  // Elemente nach der dritten Spalte (Time) sortieren, leere Einträge am Ende
        {
            if (!string.IsNullOrEmpty(x.SubItems[3].Text) && !string.IsNullOrEmpty(y.SubItems[3].Text)) { return string.Compare(x.SubItems[3].Text, y.SubItems[3].Text, StringComparison.OrdinalIgnoreCase); }
            else if (!string.IsNullOrEmpty(x.SubItems[3].Text)) { return -1; } // Wenn nur eines der Elemente Text hat, soll das mit Text zuerst kommen
            else if (!string.IsNullOrEmpty(y.SubItems[3].Text)) { return 1; }
            else { return 0; } // Beide Elemente haben keinen Text, beliebige Reihenfolge
        });
        aLV.Items.Clear();
        aLV.Items.AddRange(items); // Sortierte Elemente in das ListView übertragen
        SelectFirstEmptyRow();
        lblRepeat.Visible = cbRepeatActionsDaily.Checked && ContainsTextInCheckedItems(aLV) > 0;
    }

    /// <summary>Markiert die erste freie Zeile, damit „Edit“ eine neue Aufgabe anlegt. Bisher blieb die erste bzw. zuletzt bearbeitete
    /// Aufgabe markiert, und ein erneutes „Edit“ überschrieb sie – für Anwender sah es aus, als ließe sich nur eine Aufgabe planen.
    /// Eine vorhandene Aufgabe ändert man, indem man sie anklickt. Sind alle Zeilen belegt, bleibt die erste markiert.</summary>
    private void SelectFirstEmptyRow()
    {
        if (aLV.Items.Count == 0) { return; }
        var row = aLV.Items.Cast<ListViewItem>().FirstOrDefault(static item => string.IsNullOrEmpty(item.SubItems[1].Text)) ?? aLV.Items[0];
        row.Selected = row.Focused = true;
        row.EnsureVisible();
    }


    private void BtnEdit_Click(object sender, EventArgs e)
    {
        if (aLV.SelectedItems.Count > 0)
        {
            using FrmTask frmTask = new();
            if (TopMost) { frmTask.TopMost = true; }

            var s = aLV.SelectedItems[0].SubItems[1].Text;
            if (frmTask.RBtnPlay.Text.Equals(s)) { frmTask.RBtnPlay.Checked = true; }
            else if (frmTask.RBtnStop.Text.Equals(s)) { frmTask.RBtnStop.Checked = true; }
            else if (frmTask.RBtnRecord.Text.Equals(s)) { frmTask.RBtnRecord.Checked = true; }
            else if (frmTask.RBtnRecStop.Text.Equals(s)) { frmTask.RBtnRecStop.Checked = true; }
            else if (frmTask.RBtnSleep.Text.Equals(s)) { frmTask.RBtnSleep.Checked = true; }
            else if (frmTask.RBtnHibernate.Text.Equals(s)) { frmTask.RBtnHibernate.Checked = true; }
            else if (frmTask.RBtnShutdown.Text.Equals(s)) { frmTask.RBtnShutdown.Checked = true; }

            foreach (var station in stations) { frmTask.CmBxStations.Items.Add(station); }
            if (!string.IsNullOrEmpty(aLV.SelectedItems[0].SubItems[2].Text))
            {
                frmTask.CmBxStations.Text = aLV.SelectedItems[0].SubItems[2].Text;
            }
            else { frmTask.CmBxStations.Text = frmTask.RBtnPlay.Checked || frmTask.RBtnRecord.Checked ? stations[0] : string.Empty; }
            if (!string.IsNullOrEmpty(aLV.SelectedItems[0].SubItems[3].Text))
            {
                frmTask.NUDHH.Text = aLV.SelectedItems[0].SubItems[3].Text.Split(':').FirstOrDefault();
                frmTask.NUDMM.Text = aLV.SelectedItems[0].SubItems[3].Text.Split(':').LastOrDefault();
            }
            else
            {
                var next = DateTime.Now.AddMinutes(1); // Stunde und Minute aus demselben Zeitpunkt: um xx:59 sonst die vergangene volle Stunde
                frmTask.NUDHH.Text = next.Hour.ToString("D2");
                frmTask.NUDMM.Text = next.Minute.ToString("D2");
            }



            if (frmTask.ShowDialog() == DialogResult.OK)
            {
                aLV.SelectedItems[0].Checked = true;
                aLV.SelectedItems[0].SubItems[1].Text = frmTask.RBtnPlay.Checked ? frmTask.RBtnPlay.Text :
                    frmTask.RBtnStop.Checked ? frmTask.RBtnStop.Text :
                    frmTask.RBtnRecord.Checked ? frmTask.RBtnRecord.Text :
                    frmTask.RBtnRecStop.Checked ? frmTask.RBtnRecStop.Text :
                    frmTask.RBtnSleep.Checked ? frmTask.RBtnSleep.Text :
                    frmTask.RBtnHibernate.Checked ? frmTask.RBtnHibernate.Text :
                    frmTask.RBtnShutdown.Checked ? frmTask.RBtnShutdown.Text : string.Empty;

                aLV.SelectedItems[0].SubItems[2].Text = frmTask.CmBxStations.Text; // short station text

                aLV.SelectedItems[0].SubItems[3].Text = frmTask.NUDHH.Value.ToString().PadLeft(2, '0') + ":" + frmTask.NUDMM.Value.ToString().PadLeft(2, '0');
                SelectFirstEmptyRow(); // das nächste „Edit“ legt eine weitere Aufgabe an, statt diese zu überschreiben
            }
        }
    }

    private void TimerListview_MouseDoubleClick(object sender, MouseEventArgs e)
    {
        if (aLV.SelectedItems.Count > 0)
        {
            aLV.SelectedItems[0].Checked = false;
            BtnEdit_Click(null!, EventArgs.Empty);
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Escape:
                {
                    Close();
                    return true;
                }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void BtnDelete_Click(object sender, EventArgs e)
    {
        if (aLV.SelectedItems.Count > 0)
        {
            var x = aLV.SelectedItems[0].Index;
            aLV.SelectedItems[0].Remove();
            aLV.Items.Add(new ListViewItem(["", "", "", ""]));
            if (x >= 0 && !string.IsNullOrEmpty(aLV.Items[x].SubItems[1].Text)) { aLV.Items[x].Selected = true; }
            else if (x > 0 && !string.IsNullOrEmpty(aLV.Items[x - 1].SubItems[1].Text)) { aLV.Items[x - 1].Selected = true; }
        }
    }

    private void ALV_ItemCheck(object sender, ItemCheckEventArgs e)
    {
        if (checkFromDoubleClick) // prevent listview item checked from double-click
        {
            e.NewValue = e.CurrentValue;
            checkFromDoubleClick = false;
        }
    }

    private void ALV_MouseDown(object sender, MouseEventArgs e)
    {
        if ((e.Button == MouseButtons.Left) && (e.Clicks > 1)) { checkFromDoubleClick = true; } // Is this a double-click?
    }

    private void CbRepeatActionsDaily_CheckedChanged(object sender, EventArgs e)
    {
        if (ActiveControl != null && ActiveControl == cbRepeatActionsDaily && aLV.CheckedItems.Count.Equals(0)) { cbRepeatActionsDaily.Checked = false; }
        else
        {
            lblRepeat.Visible = ActiveControl != null && ActiveControl == cbRepeatActionsDaily && cbRepeatActionsDaily.Checked && ContainsTextInCheckedItems(aLV) > 0;
        }
    }

    private int ContainsTextInCheckedItems(ListView listView)
    {
        var returnValue = 0;
        foreach (ListViewItem item in listView.CheckedItems)
        {
            if (item.SubItems[1].Text == Lng.T(Utilities.TaskNames[6])) // die ListView zeigt die übersetzten Task-Namen
            {
                lblRepeat.Text = Lng.T("Caution: The computer is shut down every day!");
                returnValue = 2;
            }
            else if (item.SubItems[1].Text == Lng.T(Utilities.TaskNames[5]))
            {
                lblRepeat.Text = Lng.T("Caution: The computer hibernates every day!");
                returnValue = returnValue == 0 ? 1 : returnValue;
            }
        }
        return returnValue;
    }


    private void ALV_ItemChecked(object sender, ItemCheckedEventArgs e)
    {
        if (ActiveControl != null && ActiveControl == aLV && aLV.CheckedItems.Count.Equals(0)) { cbRepeatActionsDaily.Checked = false; }
        else
        {
            lblRepeat.Visible = ActiveControl != null && ActiveControl == aLV && cbRepeatActionsDaily.Checked && ContainsTextInCheckedItems(aLV) > 0;
        }
    }

    //private void FrmSchedule_HelpButtonClicked(object sender, System.ComponentModel.CancelEventArgs e)
    //{
    //    e.Cancel = true;
    //    Utilities.ErrorMsgTaskDlg(Handle, helpText, Application.ProductName, TaskDialogIcon.None);
    //}

    //private void FrmSchedule_HelpRequested(object sender, HelpEventArgs hlpevent)
    //{
    //    hlpevent.Handled = true;
    //    Utilities.ErrorMsgTaskDlg(Handle, helpText, Application.ProductName, TaskDialogIcon.None);
    //}

}
