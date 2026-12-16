using System.Windows;
using System.Windows.Markup;

namespace Qingjian
{
    internal static class PopupTheme
    {
        internal static void Install()
        {
            Application.Current.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
 <Style TargetType='ContextMenu'>
  <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI'/><Setter Property='FontSize' Value='12.5'/><Setter Property='Foreground' Value='{DynamicResource AppInk}'/><Setter Property='Background' Value='{DynamicResource AppMenuBg}'/><Setter Property='HasDropShadow' Value='False'/><Setter Property='TextOptions.TextFormattingMode' Value='Display'/><Setter Property='TextOptions.TextRenderingMode' Value='ClearType'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ContextMenu'>
   <Border Background='{TemplateBinding Background}' BorderBrush='{DynamicResource AppControlBorder}' BorderThickness='1' CornerRadius='10' Padding='4' Margin='8'>
    <Border.Effect><DropShadowEffect BlurRadius='16' ShadowDepth='4' Opacity='0.18'/></Border.Effect>
    <ScrollViewer CanContentScroll='True' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' MaxHeight='540'><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Cycle'/></ScrollViewer>
   </Border>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='MenuItem'>
  <Setter Property='Foreground' Value='{DynamicResource AppInk}'/><Setter Property='Background' Value='Transparent'/><Setter Property='Padding' Value='10,6'/><Setter Property='Margin' Value='1'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'>
   <Grid>
    <Border x:Name='Row' Background='{TemplateBinding Background}' CornerRadius='5' Padding='{TemplateBinding Padding}' MinHeight='30'>
     <Grid><Grid.ColumnDefinitions><ColumnDefinition Width='20'/><ColumnDefinition Width='*' MinWidth='105'/><ColumnDefinition Width='Auto'/><ColumnDefinition Width='12'/></Grid.ColumnDefinitions>
      <ContentPresenter x:Name='Icon' ContentSource='Icon' VerticalAlignment='Center'/>
      <Path x:Name='Check' Data='M 1.5,5 L 4.2,7.8 L 9.5,2.2' Stroke='{DynamicResource AppAccent}' StrokeThickness='1.5' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' Width='11' Height='10' Visibility='Collapsed' VerticalAlignment='Center'/>
      <ContentPresenter Grid.Column='1' ContentSource='Header' RecognizesAccessKey='True' VerticalAlignment='Center'/>
      <TextBlock Grid.Column='2' Text='{TemplateBinding InputGestureText}' Foreground='{DynamicResource AppMuted}' Margin='16,0,0,0' FontSize='11' VerticalAlignment='Center'/>
      <Path x:Name='Arrow' Grid.Column='3' Data='M 1,1 L 4.5,4.5 L 1,8' Stroke='{DynamicResource AppMuted}' StrokeThickness='1.2' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Width='6' Height='9' Visibility='Collapsed' HorizontalAlignment='Right' VerticalAlignment='Center'/>
     </Grid>
    </Border>
    <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsSubmenuOpen}' Placement='Right' PlacementTarget='{Binding ElementName=Row}' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
     <Border Background='{DynamicResource AppMenuBg}' BorderBrush='{DynamicResource AppControlBorder}' BorderThickness='1' CornerRadius='10' Padding='4' Margin='8'>
      <Border.Effect><DropShadowEffect BlurRadius='16' ShadowDepth='4' Opacity='0.18'/></Border.Effect>
      <ScrollViewer CanContentScroll='True' VerticalScrollBarVisibility='Auto' MaxHeight='540'><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Cycle'/></ScrollViewer>
     </Border>
    </Popup>
   </Grid>
   <ControlTemplate.Triggers>
    <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Background' Value='{DynamicResource AppMenuHighlight}'/></Trigger>
    <Trigger Property='IsChecked' Value='True'><Setter TargetName='Check' Property='Visibility' Value='Visible'/><Setter TargetName='Icon' Property='Visibility' Value='Collapsed'/></Trigger>
    <Trigger Property='HasItems' Value='True'><Setter TargetName='Arrow' Property='Visibility' Value='Visible'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Row' Property='Opacity' Value='0.4'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='Separator'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Separator'><Border Height='1' Background='{DynamicResource AppBorder}' Margin='10,4'/></ControlTemplate></Setter.Value></Setter></Style>
 <Style x:Key='AppearanceSwatch' TargetType='Button'>
  <Setter Property='Cursor' Value='Hand'/><Setter Property='BorderThickness' Value='0'/><Setter Property='BorderBrush' Value='{DynamicResource AppAccent}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Grid>
   <Border x:Name='Ring' CornerRadius='20' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'/>
   <Ellipse Fill='{TemplateBinding Background}' Stroke='#1F000000' StrokeThickness='1' Margin='4'/><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
  </Grid><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Ring' Property='BorderThickness' Value='1'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Ring' Property='BorderThickness' Value='2'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='AppearanceTrack' TargetType='RepeatButton'><Setter Property='Focusable' Value='False'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Height='4' CornerRadius='2' Background='{TemplateBinding Background}'/></ControlTemplate></Setter.Value></Setter></Style>
 <Style x:Key='AppearanceSlider' TargetType='Slider'>
  <Setter Property='Height' Value='24'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>
   <Grid Margin='1,0'><Track x:Name='PART_Track' Minimum='{TemplateBinding Minimum}' Maximum='{TemplateBinding Maximum}' Value='{Binding Value, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'>
    <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource AppearanceTrack}' Background='{DynamicResource AppAccent}' Command='{x:Static Slider.DecreaseLarge}'/></Track.DecreaseRepeatButton>
    <Track.Thumb><Thumb Width='16' Height='16' Cursor='Hand'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='{DynamicResource AppAccent}' Stroke='White' StrokeThickness='2.5'><Ellipse.Effect><DropShadowEffect BlurRadius='3' ShadowDepth='1' Opacity='0.22'/></Ellipse.Effect></Ellipse></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
    <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource AppearanceTrack}' Background='{DynamicResource AppSubtle}' Command='{x:Static Slider.IncreaseLarge}'/></Track.IncreaseRepeatButton>
   </Track></Grid>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='AppearanceToggle' TargetType='CheckBox'>
  <Setter Property='Cursor' Value='Hand'/><Setter Property='Foreground' Value='{DynamicResource AppInk}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><Grid Height='30'>
   <Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions><ContentPresenter VerticalAlignment='Center'/>
   <Border x:Name='Track' Grid.Column='1' Width='38' Height='20' CornerRadius='10' Background='Transparent' BorderBrush='#868E96' BorderThickness='1' VerticalAlignment='Center'><Ellipse x:Name='Knob' Width='12' Height='12' Fill='{DynamicResource AppMuted}' Margin='3' HorizontalAlignment='Left'/></Border>
  </Grid><ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Track' Property='Background' Value='{DynamicResource AppAccent}'/><Setter TargetName='Track' Property='BorderBrush' Value='{DynamicResource AppAccent}'/><Setter TargetName='Knob' Property='Fill' Value='White'/><Setter TargetName='Knob' Property='HorizontalAlignment' Value='Right'/></Trigger><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Track' Property='Opacity' Value='0.88'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Track' Property='BorderBrush' Value='{DynamicResource AppAccent}'/><Setter TargetName='Track' Property='BorderThickness' Value='1.5'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
</ResourceDictionary>"));
        }
    }
}
