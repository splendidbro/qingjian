using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace Qingjian
{
    internal static class DialogUi
    {
        internal static void Install(Window window)
        {
            // Keep these resources local: desktop-note editors retain their own theme colors.
            window.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
 <Style TargetType='TabControl'>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TabControl'><Grid KeyboardNavigation.TabNavigation='Local'>
   <Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='*'/></Grid.RowDefinitions>
   <Border Background='{DynamicResource AppSubtle}' CornerRadius='7' Padding='3' Margin='0,0,0,12'><TabPanel IsItemsHost='True' KeyboardNavigation.TabIndex='1'/></Border>
   <Border Grid.Row='1' Background='{DynamicResource AppCard}' CornerRadius='8' BorderBrush='{DynamicResource AppBorder}' BorderThickness='1'><ContentPresenter x:Name='PART_SelectedContentHost' ContentSource='SelectedContent' Margin='1' KeyboardNavigation.TabIndex='2'/></Border>
  </Grid></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='TabItem'>
  <Setter Property='Foreground' Value='{DynamicResource AppMuted}'/><Setter Property='Padding' Value='14,7'/><Setter Property='Cursor' Value='Hand'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TabItem'><Border x:Name='Tab' Background='Transparent' CornerRadius='5' Padding='{TemplateBinding Padding}' BorderThickness='1' BorderBrush='Transparent'><ContentPresenter x:Name='Label' ContentSource='Header' RecognizesAccessKey='True' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Tab' Property='Background' Value='{DynamicResource AppHover}'/></Trigger>
    <Trigger Property='IsSelected' Value='True'><Setter TargetName='Tab' Property='Background' Value='{DynamicResource AppCard}'/><Setter TargetName='Tab' Property='BorderBrush' Value='{DynamicResource AppControlBorder}'/><Setter Property='Foreground' Value='{DynamicResource AppInk}'/><Setter TargetName='Label' Property='TextElement.FontWeight' Value='SemiBold'/></Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Tab' Property='BorderBrush' Value='{DynamicResource AppAccent}'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='TextBox' BasedOn='{StaticResource {x:Type TextBox}}'>
  <Setter Property='Background' Value='{DynamicResource AppInputBg}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'><Border x:Name='Field' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='5'><ScrollViewer x:Name='PART_ContentHost'/></Border><ControlTemplate.Triggers>
   <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Field' Property='BorderBrush' Value='{DynamicResource AppAccent}'/><Setter TargetName='Field' Property='BorderThickness' Value='1'/></Trigger>
   <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
  </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='PasswordBox'>
  <Setter Property='Foreground' Value='{DynamicResource AppInk}'/><Setter Property='Background' Value='{DynamicResource AppInputBg}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='PasswordBox'><Border x:Name='Field' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='5'><ScrollViewer x:Name='PART_ContentHost'/></Border><ControlTemplate.Triggers>
   <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Field' Property='BorderBrush' Value='{DynamicResource AppAccent}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
  </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='DatePicker'>
  <Setter Property='Foreground' Value='{DynamicResource AppInk}'/><Setter Property='Background' Value='{DynamicResource AppInputBg}'/><Setter Property='BorderBrush' Value='{DynamicResource AppControlBorder}'/><Setter Property='BorderThickness' Value='1'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='DatePicker'><Border x:Name='Field' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='5'><Grid x:Name='PART_Root'>
   <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='32'/></Grid.ColumnDefinitions>
   <DatePickerTextBox x:Name='PART_TextBox' Foreground='{TemplateBinding Foreground}' Background='Transparent' BorderThickness='0' Padding='9,4' VerticalContentAlignment='Center'/>
   <Button x:Name='PART_Button' Grid.Column='1' Margin='2' Padding='0' Background='Transparent' ToolTip='选择日期' AutomationProperties.Name='选择日期'><Path Data='M1,3 L13,3 L13,14 L1,14 Z M1,6 L13,6 M4,1 L4,4 M10,1 L10,4' Stroke='{DynamicResource AppMuted}' StrokeThickness='1.2' Width='15' Height='15'/></Button>
   <Popup x:Name='PART_Popup' Placement='Bottom' StaysOpen='False' AllowsTransparency='True' Focusable='False'/>
  </Grid></Border><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Field' Property='BorderBrush' Value='{DynamicResource AppAccent}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='Expander'>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Expander'><StackPanel>
   <ToggleButton IsChecked='{Binding IsExpanded, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}' Content='{TemplateBinding Header}' HorizontalContentAlignment='Left'>
    <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border x:Name='Header' Background='Transparent' CornerRadius='5' Padding='8,7' BorderThickness='1' BorderBrush='Transparent'><DockPanel><Path x:Name='Arrow' Data='M 1,1 L 4.5,4.5 L 1,8' Stroke='{DynamicResource AppMuted}' StrokeThickness='1.25' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Width='14' Height='9' VerticalAlignment='Center'/><ContentPresenter/></DockPanel></Border><ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Arrow' Property='Data' Value='M 0.5,2.5 L 4,6 L 7.5,2.5'/></Trigger><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Header' Property='Background' Value='{DynamicResource AppHover}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Header' Property='BorderBrush' Value='{DynamicResource AppAccent}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></ToggleButton.Template>
   </ToggleButton>
   <ContentPresenter x:Name='Details' ContentSource='Content' Visibility='Collapsed' Margin='9,4,9,8'/>
  </StackPanel><ControlTemplate.Triggers><Trigger Property='IsExpanded' Value='True'><Setter TargetName='Details' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
</ResourceDictionary>"));
        }
        internal static Expander Details(string title, string text)
        {
            TextBlock content = Ui.Text(text, 12, Ui.Muted); content.LineHeight = 20;
            return new Expander { Header = title, Content = content, FontSize = 12, Foreground = Ui.Muted, Margin = new Thickness(0, 7, 0, 7) };
        }
    }
}
