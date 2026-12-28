// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Look of buttons, fields, menus and scroll bars for all windows. Deliberately without a third-party library: the editor stays a single file
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

public partial class Editor
{
    static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

    const string Styles =
        @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Style TargetType='Button'>
  <Setter Property='Foreground' Value='#1B2430'/><Setter Property='Background' Value='White'/><Setter Property='BorderBrush' Value='#D5DAE1'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
    <Grid x:Name='alles'>
      <Border x:Name='r' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='5'/>
      <Border x:Name='h' Background='#0F1B2430' CornerRadius='5' Visibility='Collapsed'/>
      <StackPanel Orientation='Horizontal' HorizontalAlignment='Center' VerticalAlignment='Center' Margin='{TemplateBinding Padding}'>
        <TextBlock x:Name='symbol' Text='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='15' FontWeight='Normal' VerticalAlignment='Center' Margin='0,1,8,0'/>
        <ContentPresenter x:Name='text' VerticalAlignment='Center'/>
      </StackPanel>
    </Grid>
    <ControlTemplate.Triggers>
      <Trigger Property='Tag' Value='{x:Null}'><Setter TargetName='symbol' Property='Visibility' Value='Collapsed'/></Trigger>
      <Trigger Property='Content' Value='{x:Null}'><Setter TargetName='text' Property='Visibility' Value='Collapsed'/><Setter TargetName='symbol' Property='Margin' Value='0'/></Trigger>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='h' Property='Visibility' Value='Visible'/></Trigger>
      <Trigger Property='IsPressed' Value='True'><Setter TargetName='h' Property='Background' Value='#221B2430'/></Trigger>
      <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='r' Property='BorderBrush' Value='#1B2430'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter TargetName='alles' Property='Opacity' Value='0.4'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
</Style>
<Style TargetType='TextBox'>
  <Setter Property='Background' Value='White'/><Setter Property='BorderBrush' Value='#D5DAE1'/><Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='MinHeight' Value='30'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'>
    <Border x:Name='r' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='5'>
      <ScrollViewer x:Name='PART_ContentHost' Margin='3,0' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/></Border>
    <ControlTemplate.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='r' Property='BorderBrush' Value='#A3ACB9'/></Trigger>
      <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='r' Property='BorderBrush' Value='#2F6FDE'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter TargetName='r' Property='Opacity' Value='0.5'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
</Style>
<Style TargetType='PasswordBox'>
  <Setter Property='Background' Value='White'/><Setter Property='BorderBrush' Value='#D5DAE1'/><Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='MinHeight' Value='30'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='PasswordBox'>
    <Border x:Name='r' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='5'>
      <ScrollViewer x:Name='PART_ContentHost' Margin='3,0' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/></Border>
    <ControlTemplate.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='r' Property='BorderBrush' Value='#A3ACB9'/></Trigger>
      <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='r' Property='BorderBrush' Value='#2F6FDE'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter TargetName='r' Property='Opacity' Value='0.5'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
</Style>
<ControlTemplate x:Key='nurText' TargetType='TextBox'><ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center'/></ControlTemplate>
<ControlTemplate x:Key='pfeil' TargetType='ToggleButton'><Border Background='Transparent'><TextBlock Text='&#xE70D;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='10' Foreground='#5B6472' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,10,0'/></Border></ControlTemplate>
<Style TargetType='ComboBoxItem'>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'>
    <Border x:Name='r' Background='Transparent' CornerRadius='4' Padding='8,5'><ContentPresenter/></Border>
    <ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='r' Property='Background' Value='#E8F0FD'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
</Style>
<Style x:Key='bereich' TargetType='ListBoxItem'>
  <Setter Property='HorizontalContentAlignment' Value='Stretch'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'>
    <Border x:Name='r' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' CornerRadius='5' Padding='10,7' Margin='0,0,0,2'><ContentPresenter/></Border>
    <ControlTemplate.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='r' Property='Background' Value='#0F1B2430'/></Trigger>
      <Trigger Property='IsSelected' Value='True'><Setter TargetName='r' Property='Background' Value='White'/><Setter TargetName='r' Property='BorderBrush' Value='#D7DAE0'/><Setter Property='FontWeight' Value='SemiBold'/></Trigger>
      <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='r' Property='BorderBrush' Value='#2F6FDE'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
</Style>
<Style x:Key='vorschauzeile' TargetType='ListViewItem'>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListViewItem'>
    <Border x:Name='r' Background='Transparent' BorderBrush='Transparent' BorderThickness='3,0,0,0' Padding='0,3'><GridViewRowPresenter VerticalAlignment='Center'/></Border>
    <ControlTemplate.Triggers>
      <Trigger Property='IsSelected' Value='True'><Setter TargetName='r' Property='Background' Value='#E8F0FD'/><Setter TargetName='r' Property='BorderBrush' Value='#2F6FDE'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
</Style>
<Style x:Key='zeile' TargetType='RadioButton'>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'>
    <Border x:Name='r' Background='Transparent' BorderBrush='#D7DAE0' BorderThickness='1' CornerRadius='5' Padding='12,6'><ContentPresenter/></Border>
    <ControlTemplate.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='r' Property='BorderBrush' Value='#A3ACB9'/></Trigger>
      <Trigger Property='IsChecked' Value='True'><Setter TargetName='r' Property='Background' Value='#E8F0FD'/><Setter TargetName='r' Property='BorderBrush' Value='#2F6FDE'/></Trigger>
      <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='r' Property='BorderBrush' Value='#1B2430'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
</Style>
<Style TargetType='ComboBox'>
  <Setter Property='MinHeight' Value='30'/><Setter Property='BorderBrush' Value='#D5DAE1'/><Setter Property='Foreground' Value='#1B2430'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'>
    <Grid>
      <Border x:Name='r' Background='White' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='5'/>
      <ToggleButton Template='{StaticResource pfeil}' Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'/>
      <ContentPresenter x:Name='wahl' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' IsHitTestVisible='False' VerticalAlignment='Center' Margin='9,0,28,0'/>
      <TextBox x:Name='PART_EditableTextBox' Style='{x:Null}' Template='{StaticResource nurText}' Background='Transparent' Visibility='Collapsed' VerticalAlignment='Center' Margin='7,0,28,0' IsReadOnly='{TemplateBinding IsReadOnly}'/>
      <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False' Placement='Bottom'>
        <Border Background='White' BorderBrush='#D5DAE1' BorderThickness='1' CornerRadius='8' Padding='4' Margin='0,3,0,0' MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
          <ScrollViewer><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/></ScrollViewer></Border>
      </Popup>
    </Grid>
    <ControlTemplate.Triggers>
      <Trigger Property='IsEditable' Value='True'><Setter TargetName='PART_EditableTextBox' Property='Visibility' Value='Visible'/><Setter TargetName='wahl' Property='Visibility' Value='Collapsed'/><Setter Property='IsTabStop' Value='False'/></Trigger>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='r' Property='BorderBrush' Value='#A3ACB9'/></Trigger>
      <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='r' Property='BorderBrush' Value='#2F6FDE'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter TargetName='r' Property='Opacity' Value='0.5'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
</Style>
<Style TargetType='ContextMenu'>
  <Setter Property='FontSize' Value='14'/><Setter Property='FontFamily' Value='Segoe UI'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ContextMenu'>
    <Border Background='White' BorderBrush='#D5DAE1' BorderThickness='1' CornerRadius='8' Padding='4' Margin='0,3,0,0'><ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Cycle'/></ScrollViewer></Border>
  </ControlTemplate></Setter.Value></Setter>
</Style>
<Style TargetType='MenuItem'>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'>
    <Border x:Name='r' Background='Transparent' CornerRadius='4' Padding='8,6,16,6'>
      <StackPanel Orientation='Horizontal'><TextBlock x:Name='haken' Text='&#xE73E;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' Foreground='#2F6FDE' FontSize='12' Width='20' VerticalAlignment='Center' Visibility='Collapsed'/><ContentPresenter ContentSource='Icon' VerticalAlignment='Center'/><ContentPresenter ContentSource='Header' RecognizesAccessKey='True'/></StackPanel></Border>
    <ControlTemplate.Triggers>
      <Trigger Property='IsCheckable' Value='True'><Setter TargetName='haken' Property='Visibility' Value='Hidden'/></Trigger>
      <Trigger Property='IsChecked' Value='True'><Setter TargetName='haken' Property='Visibility' Value='Visible'/></Trigger>
      <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='r' Property='Background' Value='#E8F0FD'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter Property='Foreground' Value='#8A93A1'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
</Style>
<Style x:Key='griff' TargetType='Thumb'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Thumb'><Border x:Name='r' Background='#B9C0CB' CornerRadius='4' Margin='3'/>
  <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='r' Property='Background' Value='#8A93A1'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='trenner' TargetType='Thumb'><Setter Property='Cursor' Value='SizeWE'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Thumb'><Border Background='Transparent'><Border x:Name='r' Width='1' Background='{TemplateBinding BorderBrush}' HorizontalAlignment='Center'/></Border>
  <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='r' Property='Background' Value='#2F6FDE'/><Setter TargetName='r' Property='Width' Value='3'/></Trigger><Trigger Property='IsDragging' Value='True'><Setter TargetName='r' Property='Background' Value='#2F6FDE'/><Setter TargetName='r' Property='Width' Value='3'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='bahn' TargetType='RepeatButton'><Setter Property='Focusable' Value='False'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ScrollBar'>
  <Setter Property='Width' Value='13'/><Setter Property='MinWidth' Value='0'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent'>
    <Track x:Name='PART_Track' IsDirectionReversed='True'><Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource bahn}' Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton><Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource bahn}' Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton><Track.Thumb><Thumb Style='{StaticResource griff}' MinHeight='36'/></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter>
  <Style.Triggers><Trigger Property='Orientation' Value='Horizontal'><Setter Property='Width' Value='Auto'/><Setter Property='Height' Value='13'/><Setter Property='MinHeight' Value='0'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent'>
    <Track x:Name='PART_Track'><Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource bahn}' Command='ScrollBar.PageLeftCommand'/></Track.DecreaseRepeatButton><Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource bahn}' Command='ScrollBar.PageRightCommand'/></Track.IncreaseRepeatButton><Track.Thumb><Thumb Style='{StaticResource griff}' MinWidth='36'/></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter></Trigger></Style.Triggers>
</Style>
</ResourceDictionary>";

    static void LoadStyles()
    {
        if (Application.Current.Resources.MergedDictionaries.Count == 0)
            Application.Current.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Styles));
    }

    static Button WithIcon(Button button, string chars)
    {
        button.Tag = chars;
        return button;
    }

    // For everything that is not the next step: without a frame, only gets its color under the mouse
    static Button Flat(Button button)
    {
        button.Background = Brushes.Transparent;
        button.BorderBrush = Brushes.Transparent;
        button.Foreground = Hue("#414B5A");
        return button;
    }
}
