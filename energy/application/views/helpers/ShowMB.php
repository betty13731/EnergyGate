<?php

class Zend_View_Helper_ShowMB extends Zend_View_Helper_Abstract
{
    public function showMB($num)
    {
        if ($num==0) { return "-";}
        return number_format($num/1000,4);
    }
}