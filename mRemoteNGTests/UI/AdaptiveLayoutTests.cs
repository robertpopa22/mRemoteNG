using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using mRemoteNG.UI;
using NUnit.Framework;

namespace mRemoteNGTests.UI;

[TestFixture]
[Apartment(ApartmentState.STA)]
public class AdaptiveLayoutTests
{
    private sealed class MeasurementLabel : Label
    {
        public int MinimumRowCountMeasured { get; private set; } = int.MaxValue;

        public override Size GetPreferredSize(Size proposedSize)
        {
            if (Parent is TableLayoutPanel { Name: "adaptiveContent" } table)
                MinimumRowCountMeasured = System.Math.Min(MinimumRowCountMeasured, table.Controls.Count);
            return base.GetPreferredSize(proposedSize);
        }
    }

    [Test]
    public void ReflowMeasuresContentAfterAllRowsHaveBeenAdded()
    {
        const int rowCount = 20;
        using var panel = new Panel { Size = new Size(500, 700) };
        var labels = new MeasurementLabel[rowCount];
        for (int row = 0; row < rowCount; row++)
        {
            labels[row] = new MeasurementLabel { Text = $"Option {row}", Location = new Point(10, 10 + row * 30) };
            panel.Controls.Add(labels[row]);
        }

        AdaptiveLayout.Prepare(panel);
        panel.PerformLayout();

        foreach (var label in labels)
            Assert.That(label.MinimumRowCountMeasured, Is.EqualTo(rowCount),
                "Adding each row must not remeasure a partially populated table");
    }

    [Test]
    public void LargerFontKeepsStaggeredLabelAndInputInsideTheirCells()
    {
        using var form = new Form { ClientSize = new Size(420, 180), AutoScaleMode = AutoScaleMode.Font };
        var label = new Label { Text = "Username", AutoSize = true, Location = new Point(12, 15) };
        var input = new TextBox { Location = new Point(100, 12), Width = 220, UseSystemPasswordChar = true };
        form.Controls.AddRange([label, input]);
        AdaptiveLayout.Prepare(form);
        using var font = new Font("Segoe UI", 14);
        mRemoteNG.Themes.InterfaceFont.Apply(form, font);
        form.PerformLayout();

        Assert.Multiple(() =>
        {
            Assert.That(label.Width, Is.GreaterThan(60), "caption must not collapse to individual letters");
            Assert.That(input.Right, Is.LessThanOrEqualTo(input.Parent!.ClientSize.Width));
            Assert.That(input.Bottom, Is.LessThanOrEqualTo(input.Parent.ClientSize.Height));
            Assert.That(input.UseSystemPasswordChar, Is.True);
        });
    }

    [Test]
    public void ReturningToSmallerFontShrinksInputRows()
    {
        using var panel = new Panel { Size = new Size(400, 200) };
        var input = new TextBox { Location = new Point(10, 10) };
        panel.Controls.Add(input);
        AdaptiveLayout.Prepare(panel);
        using var large = new Font("Segoe UI", 24);
        using var small = new Font("Segoe UI", 8.25f);
        mRemoteNG.Themes.InterfaceFont.Apply(panel, large);
        int largeHeight = input.Height;

        mRemoteNG.Themes.InterfaceFont.Apply(panel, small);

        Assert.That(input.Height, Is.LessThan(largeHeight));
    }

    [Test]
    public void CollapsedCellsAndHiddenControlsRemainHidden()
    {
        using var table = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Size = new Size(400, 150) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var collapsed = new Panel();
        var input = new TextBox();
        collapsed.Controls.Add(input);
        var hidden = new CheckBox { Visible = false };
        table.Controls.Add(collapsed, 0, 0);
        table.Controls.Add(hidden, 1, 0);

        AdaptiveLayout.Prepare(table);

        Assert.Multiple(() =>
        {
            Assert.That(table.ColumnStyles[0].SizeType, Is.EqualTo(SizeType.Absolute));
            Assert.That(table.ColumnStyles[0].Width, Is.Zero);
            Assert.That(input.MinimumSize, Is.EqualTo(Size.Empty));
            Assert.That(hidden.Visible, Is.False);
        });
    }

    [Test]
    public void ExistingTableCellsAndSpansSurvivePreparation()
    {
        using var panel = new Panel { Size = new Size(500, 300) };
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        var input = new TextBox();
        var message = new Label { Text = "Description", AutoSize = true };
        table.Controls.Add(input, 1, 0);
        table.Controls.Add(message, 0, 1);
        table.SetColumnSpan(message, 2);
        panel.Controls.Add(table);

        AdaptiveLayout.Prepare(panel);
        AdaptiveLayout.Prepare(panel);

        Assert.Multiple(() =>
        {
            Assert.That(input.Parent, Is.SameAs(table));
            Assert.That(table.GetPositionFromControl(input), Is.EqualTo(new TableLayoutPanelCellPosition(1, 0)));
            Assert.That(table.GetColumnSpan(message), Is.EqualTo(2));
        });
    }

    [Test]
    public void FieldsExpandWithTheContainerAndRetainInputBehavior()
    {
        using var panel = new Panel { Size = new Size(400, 150) };
        var label = new Label { Text = "Password", Location = new Point(10, 10) };
        var input = new TextBox { Text = "synthetic", UseSystemPasswordChar = true, Location = new Point(100, 10) };
        panel.Controls.AddRange([label, input]);
        AdaptiveLayout.Prepare(panel);
        panel.PerformLayout();
        int initialWidth = input.Width;

        panel.Width = 700;
        panel.PerformLayout();

        Assert.Multiple(() =>
        {
            Assert.That(input.Width, Is.GreaterThan(initialWidth));
            Assert.That(input.UseSystemPasswordChar, Is.True);
            Assert.That(input.Text, Is.EqualTo("synthetic"));
        });
    }

    [Test]
    public void PictureBoxesKeepTheirWidthAndAspectModeWhenTheContainerWidens()
    {
        using var panel = new Panel { Size = new Size(400, 260) };
        using var bitmap = new Bitmap(64, 64);
        var logo = new PictureBox
        {
            Image = bitmap,
            Location = new Point(47, 20),
            Size = new Size(94, 76),
            SizeMode = PictureBoxSizeMode.StretchImage,
        };
        var label = new Label { Text = "Server name or IP:", Location = new Point(10, 120) };
        var input = new TextBox { Location = new Point(140, 120), Width = 180 };
        var statusIcon = new mRemoteNG.UI.Controls.MrngPictureBox
        {
            Location = new Point(10, 170),
            Size = new Size(32, 32),
            SizeMode = PictureBoxSizeMode.CenterImage,
        };
        var statusText = new Label { Text = "Details", Location = new Point(50, 172) };
        panel.Controls.AddRange([logo, label, input, statusIcon, statusText]);

        AdaptiveLayout.Prepare(panel);
        panel.PerformLayout();
        int initialInputWidth = input.Width;

        panel.Width = 1100;
        panel.PerformLayout();

        Assert.Multiple(() =>
        {
            Assert.That(logo.Anchor & AnchorStyles.Right, Is.EqualTo(AnchorStyles.None));
            Assert.That(logo.SizeMode, Is.EqualTo(PictureBoxSizeMode.Zoom));
            Assert.That(logo.Size, Is.EqualTo(new Size(94, 76)));
            Assert.That(statusIcon.Anchor & AnchorStyles.Right, Is.EqualTo(AnchorStyles.None));
            Assert.That(statusIcon.Size, Is.EqualTo(new Size(32, 32)));
            Assert.That(input.Width, Is.GreaterThan(initialInputWidth));
        });
    }
}
